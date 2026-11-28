namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.ProcessosSeletivos.Edicao;
using Domain.ValueObjects;

using Kernel.Results;

using Services;

/// <summary>
/// O edital e o que a versão congela dos documentos: a classificação dos tipos de ato, os anexos e o período de
/// inscrição, e a conformidade legal. As conferências acumulam; o edital só se monta sem recusa de anexo, de repetição nem de
/// período, e a conformidade legal só se avalia com o edital montado, porque lê o dia de referência dele. As causas dos anexos e do
/// período pedidos ficam à parte (<paramref name="CausasDoPedido"/>), na ordem quantidade, cada anexo, repetição e período:
/// apontam o campo do pedido, e não o documento da configuração; a do período que vem da fase do cronograma não aponta campo.
/// </summary>
internal sealed record DocumentosConferidos(
    DadosEdital? Dados,
    ResultadoConformidade? Conformidade,
    IReadOnlyDictionary<string, TipoDeAtoCongelado>? TiposDeAto,
    IReadOnlyList<FieldError> Causas,
    IReadOnlyList<FieldError> CausasDoPedido);

public sealed class ConferenciaDosDocumentosDaOperacao(
    ConferenciaDosAnexosDoEdital anexos,
    ConferenciaDeConformidadeLegal conformidadeLegal)
{
    internal async Task<DocumentosConferidos> ConferirAsync(
        ProcessoSeletivo processo,
        EditalDeclarado edital,
        AtoEDocumentoConferidos ato,
        OrigemDoCongelamento origem,
        LeiturasDoCongelamento lidos,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<string, TipoDeAtoCongelado>> tipos = CongelamentoDosTiposDeAto.Resolver(processo, lidos.Cadastros.TiposDeAtoUnicos);
        AnexosConferidos anexosConferidos = await anexos
            .ConferirAsync(processo.Id, edital.Anexos, origem.AnexosVigentes(herdaOsDaVersao: edital.Anexos is null), cancellationToken)
            .ConfigureAwait(false);
        EditalResolvido resolvido = ResolverOEdital(processo, edital, ato.Documento, anexosConferidos);
        Result<ResultadoConformidade>? conformidade = resolvido.Dados is { } dados && processo.Identidade.TipoProcesso is { } tipo
            ? await AvaliarAsync(processo, tipo.Codigo, dados, lidos, cancellationToken).ConfigureAwait(false)
            : null;

        return new DocumentosConferidos(
            resolvido.Dados, conformidade?.Value, tipos.Value, [.. tipos.Errors, .. conformidade?.Errors ?? []], resolvido.Recusas);
    }

    // A quantidade, cada anexo, a repetição e o período são conferências independentes e somam. A repetição vale só para os anexos aceitos:
    // o anexo recusado não entra nela. O período depende só do cronograma e do pedido. O edital só se monta sem nenhuma recusa; sem período
    // resolvido, porque a fase que o ancora está sem janela, não há o que montar, e a recusa vem da conferência da configuração. O documento
    // do edital já foi conferido: o identificador vem dele, e não do pedido, que pode tê-lo ausente.
    private static EditalResolvido ResolverOEdital(
        ProcessoSeletivo processo, EditalDeclarado edital, DocumentoAPublicar documento, AnexosConferidos conferidos)
    {
        Result<PeriodoDeInscricaoResolvido>? periodo = ResolucaoDoPeriodoDeInscricao.Resolver(
            processo, edital.PeriodoInscricaoInicio, edital.PeriodoInscricaoFim);
        FieldError[] recusas = [.. conferidos.Recusas, .. RecusaDaRepeticao(conferidos.Aceitos, documento.Id), .. periodo?.Errors ?? []];
        if (recusas.Length > 0 || periodo is null)
        {
            return new EditalResolvido(null, recusas);
        }

        Result<DadosEdital> dados = DadosEdital.Criar(
            edital.Numero, periodo.Value!.Inicio, periodo.Value.Fim, documento.Id, conferidos.Aceitos);

        return new EditalResolvido(dados.Value, dados.Errors);
    }

    private static IEnumerable<FieldError> RecusaDaRepeticao(IReadOnlyList<AnexoDoEdital> aceitos, Guid documentoEditalId) =>
        AnexoDoEdital.RecusaDaRepeticao(aceitos, documentoEditalId) is { } recusa
            ? [new FieldError(ConferenciaDosAnexosDoEdital.CampoDosAnexos, recusa)]
            : [];

    private Task<Result<ResultadoConformidade>> AvaliarAsync(
        ProcessoSeletivo processo, string tipoProcessoCodigo, DadosEdital dados, LeiturasDoCongelamento lidos, CancellationToken cancellationToken) =>
        conformidadeLegal.AvaliarAsync(processo, tipoProcessoCodigo, dados.DiaDeReferenciaLegal(lidos.Fuso), lidos.Catalogo.FatosDeModalidade, cancellationToken);

    private sealed record EditalResolvido(DadosEdital? Dados, IReadOnlyList<FieldError> Recusas);
}
