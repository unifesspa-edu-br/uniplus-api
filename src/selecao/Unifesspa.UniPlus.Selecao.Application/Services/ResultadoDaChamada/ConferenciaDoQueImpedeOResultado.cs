namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que falta para o resultado de uma chamada poder ser publicado, e as análises que já têm parecer.</summary>
/// <param name="DoItem">As recusas do item do edital: o tipo do ato e, depois, o prazo de recurso.</param>
/// <param name="Tipo">Nulo quando o tipo do ato é recusado.</param>
internal sealed record SituacaoDoResultado(
    IReadOnlyList<FieldError> Impedimentos, IReadOnlyList<FieldError> DoItem, TipoAtoPublicadoView? Tipo, PrazoDaPublicacao Prazo,
    IReadOnlyList<AnaliseDoConvocado> ComParecer)
{
    /// <summary>As convocações de quem não concluiu o envio no prazo, que não passam por banca.</summary>
    public IReadOnlyList<ConvocacaoDaChamada> SemEnvio { get; init; } = [];
}

/// <summary>
/// O tipo do ato e o prazo de recurso do item, e o envio, o encaminhamento e os pareceres de todos os convocados de uma chamada. A
/// conferência mostra o que falta, e a publicação recusa pelas mesmas razões.
/// </summary>
public sealed class ConferenciaDoQueImpedeOResultado(
    AnalisesDosConvocados analises, IResolvedorFusoInstitucional fusos, PrazoPrevistoDoRecurso prazos, ConferenciaDoTipoDoItem tipos,
    EnvioDosConvocados envios)
{
    internal async Task<Result<SituacaoDoResultado>> ConferirAsync(
        ChamadaLocalizada chamada, FormulariosDaChamada envio, CancellationToken cancellationToken)
    {
        Result<SituacaoDoResultado> doItem = await DoItemAsync(chamada, cancellationToken).ConfigureAwait(false);
        if (doItem.IsFailure) return doItem;

        // Com o envio aberto, quem falta ir à banca e o que falta avaliar ainda mudam: a recusa é uma só.
        return envio.EnvioAberto(chamada.Origem.Instante)
            ? EnvioAberto(envio, doItem.Value!)
            : await DosConvocadosAsync(chamada, envio, doItem.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<SituacaoDoResultado>> DoItemAsync(ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        Result<PrazoDaPublicacao> prazo = prazos.Calcular(chamada);
        if (prazo.IsFailure) return Result<SituacaoDoResultado>.Failure(prazo.Error!);
        Result<DateOnly> dia = fusos.DiaCivilDe(chamada.Origem.Instante);
        if (dia.IsFailure) return Result<SituacaoDoResultado>.Failure(dia.Error!);
        Result<TipoAtoPublicadoView> tipo = await TipoAsync(chamada, dia.Value, cancellationToken).ConfigureAwait(false);

        return Result<SituacaoDoResultado>.Success(new([], [.. tipo.Errors, .. prazo.Value!.Recusas], tipo.Value, prazo.Value, []));
    }

    private Task<Result<TipoAtoPublicadoView>> TipoAsync(ChamadaLocalizada chamada, DateOnly dia, CancellationToken cancellationToken) =>
        tipos.TipoAsync(
            ProjecaoDosProdutosPrevistos.ProdutoDeclarado(chamada.Versao.Lida.Configuracao, chamada.Produto.ItemId)!,
            chamada.Versao.Lida.DadosDeCatalogo.TiposDeAtoCongelados!, dia, cancellationToken);

    // Quem não concluiu o envio não vai a banca alguma: o resultado é a própria falta, e não há avaliação a esperar.
    private async Task<Result<SituacaoDoResultado>> DosConvocadosAsync(
        ChamadaLocalizada chamada, FormulariosDaChamada envio, SituacaoDoResultado doItem, CancellationToken cancellationToken)
    {
        IReadOnlySet<Guid> semEnvio = await envios
            .SemConcluirAsync(chamada, envio, chamada.InscricoesConvocadas, cancellationToken).ConfigureAwait(false);
        Guid[] enviaram = [.. chamada.InscricoesConvocadas.Where(inscricaoId => !semEnvio.Contains(inscricaoId))];
        Result<ILookup<Guid, AnaliseDoConvocado>> daChamada = await analises
            .ListarAsync(chamada, enviaram, cancellationToken).ConfigureAwait(false);

        return daChamada.IsFailure
            ? Result<SituacaoDoResultado>.Failure(daChamada.Error!)
            : Result<SituacaoDoResultado>.Success(
                Situacao(doItem, enviaram, daChamada.Value!) with { SemEnvio = Convocacoes(chamada, semEnvio) });
    }

    private static ConvocacaoDaChamada[] Convocacoes(ChamadaLocalizada chamada, IReadOnlySet<Guid> inscricaoIds) =>
        [.. chamada.Convocados.Where(convocado => inscricaoIds.Contains(convocado.InscricaoId)).Select(static convocado =>
            new ConvocacaoDaChamada(convocado.Id, convocado.InscricaoId, convocado.GrupoDeVagasDeOrigem.ModalidadeCodigo))];

    private Result<SituacaoDoResultado> EnvioAberto(FormulariosDaChamada envio, SituacaoDoResultado doItem)
    {
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        return fuso.IsFailure
            ? Result<SituacaoDoResultado>.Failure(fuso.Error!)
            : Result<SituacaoDoResultado>.Success(doItem with
            {
                Impedimentos = [new FieldError(null, ResultadoDaChamadaErrors.EnvioEmAberto(envio.FimDoEnvio(), fuso.Value!))],
            });
    }

    private static SituacaoDoResultado Situacao(
        SituacaoDoResultado doItem, IReadOnlyCollection<Guid> convocados, ILookup<Guid, AnaliseDoConvocado> porPessoa)
    {
        AnaliseDoConvocado[] todas = [.. porPessoa.SelectMany(static daPessoa => daPessoa)];
        // Quem não passa por nenhuma banca do resultado também impede: publicado, ficaria sem resultado sem ninguém ver.
        int semBanca = convocados.Count(inscricaoId =>
            !porPessoa.Contains(inscricaoId) || porPessoa[inscricaoId].Any(static analise => analise.AvaliacaoId is null));
        int semParecer = todas.Count(static analise => analise.AvaliacaoId is not null && analise.ParecerVigenteId is null);
        List<FieldError> impedimentos = [];
        if (semBanca > 0) impedimentos.Add(new(null, ResultadoDaChamadaErrors.EncaminhamentoPendente(semBanca)));
        if (semParecer > 0) impedimentos.Add(new(null, ResultadoDaChamadaErrors.AvaliacaoPendente(semParecer)));
        return doItem with { Impedimentos = impedimentos, ComParecer = [.. todas.Where(static analise => analise.ParecerVigenteId is not null)] };
    }
}
