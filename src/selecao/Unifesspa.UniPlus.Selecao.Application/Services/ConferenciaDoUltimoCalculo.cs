namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using AcessoPelaBanca;

using ClassificacaoPelaBanca;

using Commands.AtosDoProcesso;

using ConsultaDosPareceres;

using Domain.Enums;
using Domain.Errors;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ValueObjects;

using DTOs;
using DTOs.PareceresDaClassificacao;

using Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confere o último cálculo da classificação de um item do edital: se ele pode ser usado e, no resultado preliminar que alguma banca
/// avaliadora da classificação avalia, se há parecer sobre todas as inscrições dele (ADR-0196). Vale para a publicação e para o documento
/// do resultado.
/// </summary>
/// <remarks>Não autoriza, não trava e não diz se o item exige cálculo: quem chama decide isso antes.</remarks>
public sealed class ConferenciaDoUltimoCalculo(
    ILeitorDoUltimoCalculoDaClassificacao ultimos, ComparacaoDoCalculoComOsDadosAtuais comparacao,
    PareceresDasInscricoesNoCalculo pareceres, AlcanceDaBancaNasInscricoes alcance)
{
    private static readonly DomainError Ausente = new(
        PublicacaoDoResultadoErrorCodes.CalculoAusente, "Este resultado ainda não tem cálculo da classificação.");

    private static readonly DomainError NaoChegouAoFim = new(
        PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim, "O cálculo da classificação parou num empate sem decisão na última vaga.");

    /// <returns>
    /// Todas as recusas, e o último cálculo do item no ciclo quando ele é o atual e chegou ao fim, mesmo que faltem pareceres.
    /// </returns>
    internal async Task<CalculoNaPublicacaoConferido> ConferirAsync(
        OcorrenciaDoItemDoEdital item, Guid produtoId, ConfiguracaoVigente vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        UltimoCalculoDaClassificacao? calculo = await ultimos.LerAsync(item, cancellationToken).ConfigureAwait(false);
        if (calculo is null) return CalculoNaPublicacaoConferido.Recusado(Ausente);
        Result<CalculoComparado> comparado = await comparacao.CompararAsync(
            item.ProcessoSeletivoId, produtoId, vigente, calculo, instante, cancellationToken).ConfigureAwait(false);
        CalculoNaPublicacaoConferido conferido = comparado.IsSuccess
            ? await DecidirAsync(new(calculo.Id, item), calculo.Situacao, produtoId, vigente, comparado.Value!, cancellationToken)
                .ConfigureAwait(false)
            : CalculoNaPublicacaoConferido.Recusado(comparado.Error!);
        return conferido with { UltimoCalculoId = calculo.Id };
    }

    // O cálculo que parou num empate não tem resultado sobre o qual dar parecer. O desatualizado tem, e a falta sai junto com a desatualização.
    private async Task<CalculoNaPublicacaoConferido> DecidirAsync(CalculoAPublicar calculo, SituacaoDoCalculo situacao, Guid produtoId,
        ConfiguracaoVigente vigente, CalculoComparado comparado, CancellationToken cancellationToken)
    {
        bool concluido = situacao == SituacaoDoCalculo.Concluido;
        DomainError? doResultado = concluido
            ? await RecusaPorFaltaDeParecerAsync(calculo, produtoId, vigente, cancellationToken).ConfigureAwait(false)
            : NaoChegouAoFim;
        IEnumerable<DomainError> daDefasagem = comparado.Motivo is { } motivo ? [Desatualizado(motivo), .. comparado.Causas ?? []] : [];
        CalculoNaPublicacaoConferido recusas = CalculoNaPublicacaoConferido.Recusado(
            [.. daDefasagem, .. new[] { doResultado }.OfType<DomainError>()]);
        return concluido && comparado.Motivo is null ? recusas with { Calculo = calculo } : recusas;
    }

    private async Task<DomainError?> RecusaPorFaltaDeParecerAsync(
        CalculoAPublicar calculo, Guid produtoId, ConfiguracaoVigente vigente, CancellationToken cancellationToken)
    {
        AtoAutorizadoDaBanca[] bancas = BancasQueDaoParecer(calculo.Item.ItemDoEdital, produtoId, vigente);
        if (bancas.Length == 0) return null;
        IReadOnlyList<InscricaoComParecer> noCalculo = await pareceres
            .ListarAsync(calculo.CalculoId, calculo.Item, null, cancellationToken).ConfigureAwait(false);
        Guid[] semParecer = [.. noCalculo.Where(static lida => lida.Parecer.AindaPrecisaDeParecer())
            .Select(static lida => lida.NoCalculo.Inscricao.InscricaoId)];
        if (semParecer.Length == 0) return null;
        int foraDoAlcance = await ForaDoAlcanceAsync(bancas, vigente, semParecer, cancellationToken).ConfigureAwait(false);
        return SemParecer(semParecer.Length, foraDoAlcance);
    }

    // Só o resultado preliminar exige o parecer: o definitivo sai do cálculo feito depois dos recursos. Sem banca que avalie o item, ninguém
    // poderia dar o parecer.
    private static AtoAutorizadoDaBanca[] BancasQueDaoParecer(string itemDoEdital, Guid produtoId, ConfiguracaoVigente vigente) =>
        ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Configuracao, produtoId)?.Papel != PapelDaPublicacaoPrevista.Preliminar
            ? []
            : [.. AtoAutorizadoDaBanca.ContextosDaClassificacao(vigente).Where(ato =>
                LugaresDaClassificacaoNaFase.DoItem(itemDoEdital, ato.TipoFaseOrigemId, vigente.Configuracao) is not null)];

    // Basta uma banca sem filtro para ninguém ficar fora. Havendo filtro em todas, uma só leitura das modalidades serve a todas elas.
    private async Task<int> ForaDoAlcanceAsync(
        AtoAutorizadoDaBanca[] bancas, ConfiguracaoVigente vigente, Guid[] inscricoes, CancellationToken cancellationToken)
    {
        FiltroDeModalidades[] filtros = [.. bancas.Select(banca => AlcanceDaBancaNasInscricoes.FiltroDa(vigente, banca)!)];
        if (filtros.Any(static filtro => !filtro.Declarado)) return 0;
        IReadOnlyDictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades = await alcance
            .ModalidadesAsync(filtros[0], inscricoes, cancellationToken).ConfigureAwait(false);
        return inscricoes.Count(id => !filtros.Any(filtro => AlcanceDaBancaNasInscricoes.Alcanca(filtro, modalidades, id)));
    }

    private static DomainError Desatualizado(MotivoDaDesatualizacaoDoCalculo motivo) => new(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado,
        $"O cálculo da classificação está desatualizado e terá de ser refeito. {motivo.Rotulo()}.");

    private static DomainError SemParecer(int quantidade, int foraDoAlcance) => new(PublicacaoDoResultadoErrorCodes.InscricoesSemParecer,
        "O resultado preliminar não pode ser publicado: faltam pareceres da banca avaliadora da classificação. "
        + $"Inscrições sem parecer sobre o cálculo atual: {quantidade}. Quem integra a banca confere as pendentes na consulta "
        + "dos pareceres da classificação, com o filtro das que ainda precisam de parecer."
        + (foraDoAlcance == 0 ? string.Empty
            : $" Dessas, as que nenhuma banca atende: {foraDoAlcance}. Corrija, por retificação, as modalidades que as bancas atendem."));
}
