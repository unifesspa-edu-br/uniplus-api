namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Services.ParecerDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O resultado que o recurso contra a classificação contesta: o que o cálculo publicado pelo ato que abriu o prazo concluiu sobre quem
/// recorreu, curso a curso, e o parecer dado sobre esse cálculo. De outra pessoa não vai dado algum, nem quem calculou ou deu o parecer.
/// </summary>
public sealed class MontagemDoResultadoContestadoDaClassificacao(
    IPublicacoesDoCalculoRepository publicacoes, ILeitorDoCalculoDasInscricoes calculos, ConfiguracaoVigenteDoProcesso configuracoes,
    IPareceresDaClassificacaoRepository pareceres, IMotivoDeDecisaoDoProcessoRepository motivos, ICifradorDeTextoSensivel cifrador,
    IDecisoesDaRequisicao requisicao)
{
    /// <summary>Quem chama já abriu o recurso contra a classificação, o que registrou o acesso à inscrição.</summary>
    internal async Task<Result<ResultadoContestadoParaABancaDto>> MontarAsync(
        RecursoAbertoPelaBanca aberto, Guid atoQueAbriuOPrazo, CancellationToken cancellationToken)
    {
        CalculoDaClassificacao? calculo = await PublicadoAsync(aberto.Julgamento, atoQueAbriuOPrazo, cancellationToken)
            .ConfigureAwait(false);

        return calculo is null
            ? Result<ResultadoContestadoParaABancaDto>.Success(Contestado(SituacaoDoResultadoContestado.SemCalculo))
            : await DoCalculoAsync(aberto, calculo, cancellationToken).ConfigureAwait(false);
    }

    // O cálculo que não traz a inscrição não diz nada dela: responde como o ato sem cálculo.
    private async Task<CalculoDaClassificacao?> PublicadoAsync(
        JulgamentoDeRecurso julgamento, Guid atoId, CancellationToken cancellationToken)
    {
        if (await publicacoes.ObterDoAtoAsync(atoId, cancellationToken).ConfigureAwait(false) is not { } publicacao) { return null; }

        CalculoDaClassificacao calculo = await calculos
            .LerAsync(julgamento.ProcessoSeletivoId, publicacao.CalculoId, [julgamento.InscricaoId], cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"O cálculo que o ato {atoId} publicou não foi encontrado.");

        return calculo.Inscricoes.Any(inscricao => inscricao.InscricaoId == julgamento.InscricaoId) ? calculo : null;
    }

    private async Task<Result<ResultadoContestadoParaABancaDto>> DoCalculoAsync(
        RecursoAbertoPelaBanca aberto, CalculoDaClassificacao calculo, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes
            .LerDaVersaoAsync(calculo.ProcessoSeletivoId, calculo.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) { return Result<ResultadoContestadoParaABancaDto>.Failure(lida.Error!); }

        ResultadoContestadoParaABancaDto publicado = await ComOParecerAsync(
            calculo, lida.Value!, aberto.Julgamento.InscricaoId, cancellationToken).ConfigureAwait(false);

        return Result<ResultadoContestadoParaABancaDto>.Success(
            publicado with { Cursos = Cursos(aberto, calculo, lida.Value!.Configuracao) });
    }

    private CursoDaInscricaoAvaliadaDto[] Cursos(
        RecursoAbertoPelaBanca aberto, CalculoDaClassificacao calculo, ConfiguracaoPublicada edital)
    {
        DecisoesDaProjecao decisoes = aberto.Permissoes();
        // Sem as decisões na requisição, a serialização omite a situação, as modalidades, a vaga, a espera e o desempate.
        requisicao.Guardar(decisoes);

        return [.. CursosDasInscricoesNoCalculo.De(calculo, edital, decisoes, EdicoesDaPessoaNoCalculo.De)[aberto.Julgamento.InscricaoId]];
    }

    // Depois de publicado o resultado não se registra parecer: o que vale para o cálculo é o que valia na publicação.
    private async Task<ResultadoContestadoParaABancaDto> ComOParecerAsync(
        CalculoDaClassificacao calculo, ConfiguracaoVigente versao, Guid inscricaoId, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, ParecerVigenteDaClassificacao> vigentes = await pareceres
            .ObterVigentesAsync(calculo.OcorrenciaDoItem(), [inscricaoId], cancellationToken).ConfigureAwait(false);
        if (PareceresQueValem.Para(calculo, vigentes.Values).GetValueOrDefault(inscricaoId) is not { } parecer)
        {
            return Contestado(SituacaoDoResultadoContestado.SemParecer);
        }

        return Contestado(
            SituacaoDoResultadoContestado.Parecer,
            await MotivoAsync(calculo, versao, parecer, cancellationToken).ConfigureAwait(false),
            await JustificativaAsync(parecer, cancellationToken).ConfigureAwait(false),
            [.. parecer.ItensDescumpridos.OrderBy(static item => item.Ordem).Select(static item => item.Item)]);
    }

    private async Task<MotivoDoParecerNoResultadoDto> MotivoAsync(
        CalculoDaClassificacao calculo, ConfiguracaoVigente versao, ParecerDaClassificacao parecer, CancellationToken cancellationToken)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao = await motivos.ListarDaVersaoPublicadaAsync(
            calculo.ProcessoSeletivoId, versao.NumeroDaVersao, cancellationToken).ConfigureAwait(false) ?? [];
        LugarDaDecisao lugar = LugarDaDecisao.DoItemDoEdital(calculo.ItemDoEdital)
            ?? throw DadoAusenteNaVersao.Erro(versao.VersaoConfiguracaoId, "o lugar do item do edital");
        MotivoDeDecisaoDoProcesso motivo = daVersao.Escolhido(parecer.MotivoId, TipoMotivoDeDecisao.Classificacao, lugar)
            ?? throw DadoAusenteNaVersao.Erro(versao.VersaoConfiguracaoId, "o motivo do parecer");

        return new(motivo.Codigo.Valor, motivo.Descricao);
    }

    private async Task<string?> JustificativaAsync(ParecerDaClassificacao parecer, CancellationToken cancellationToken) =>
        parecer.TextoComplementar is { } cifrado
            ? (await cifrador.DecifrarAsync(cifrado, cancellationToken).ConfigureAwait(false)).ParaTexto()
            : null;

    private static ResultadoContestadoParaABancaDto Contestado(SituacaoDoResultadoContestado situacao,
        MotivoDoParecerNoResultadoDto? motivo = null, string? justificativa = null, IReadOnlyList<string>? itens = null) => new(
            CodigoComRotulo<SituacaoDoResultadoContestado>.De(situacao),
            Resultado: null, Motivo: motivo, Justificativa: justificativa, ItensDoEdital: itens ?? [], Documentos: []);
}
