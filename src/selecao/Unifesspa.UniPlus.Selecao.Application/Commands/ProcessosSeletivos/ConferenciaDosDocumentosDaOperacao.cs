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
/// período. A conformidade legal se avalia sempre que o período foi resolvido, mesmo com anexo, repetição ou início e fim informados
/// indevidamente recusados, porque o dia de referência sai só do início do período da fase; com o período recusado ou com a fase sem
/// início ou sem fim, ela não se avalia. As recusas dela saem antes das do pedido. As causas dos anexos e do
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
    internal async Task<EditalResolvido> ConferirOPedidoAsync(
        ProcessoSeletivo processo, EditalDeclarado edital, AtoEDocumentoConferidos ato,
        OrigemDoCongelamento origem, CancellationToken cancellationToken)
    {
        AnexosConferidos conferidos = await anexos.ConferirAsync(
            processo.Id, edital.Anexos, origem.AnexosVigentes(herdaOsDaVersao: edital.Anexos is null), cancellationToken).ConfigureAwait(false);
        return ResolverOEdital(processo, edital, ato.Documento, conferidos);
    }

    internal async Task<DocumentoConferido> ConferirODocumentoAsync(
        ProcessoSeletivo processo, ReferenciasDaOperacao referencias, OrigemDoCongelamento origem,
        LeiturasDoCongelamento lidos, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, TipoDeAtoCongelado> tipos = CongelamentoDosTiposDeAto.Resolver(origem.DeclaracaoConferida(processo), lidos.Cadastros.TiposDeAtoUnicos);
        Result<ResultadoConformidade>? conformidade = referencias.Periodo is { } periodo && processo.Identidade.TipoProcesso is { } tipo
            ? await AvaliarAsync(processo, tipo.Codigo, periodo, lidos, cancellationToken).ConfigureAwait(false)
            : null;
        return new DocumentoConferido(conformidade?.Value, tipos, [.. conformidade?.Errors ?? []]);
    }

    internal Task<AnexosConferidos> ConferirOsAnexosComCadastroRecusadoAsync(
        ProcessoSeletivo processo, EditalDeclarado edital, OrigemDoCongelamento origem, CancellationToken cancellationToken) =>
        anexos.ConferirAsync(processo.Id, edital.Anexos, origem.AnexosVigentes(herdaOsDaVersao: false), cancellationToken);

    // As recusas dos anexos e do período são independentes e somam. O edital só se monta sem nenhuma recusa e com período
    // resolvido; com a fase que define o período sem início ou sem fim, não há o que montar, e a recusa vem da conferência da configuração.
    // O documento do edital já foi conferido: o identificador vem dele, e não do pedido, que pode tê-lo ausente. O período resolvido segue
    // junto, ainda que o edital não se monte, porque a conformidade legal só precisa do início dele.
    private static EditalResolvido ResolverOEdital(
        ProcessoSeletivo processo, EditalDeclarado edital, DocumentoAPublicar documento, AnexosConferidos conferidos)
    {
        PeriodoDeInscricaoConferido periodo = ResolucaoDoPeriodoDeInscricao.Resolver(
            processo, edital.PeriodoInscricaoInicio, edital.PeriodoInscricaoFim);
        FieldError[] recusas = [.. conferidos.Recusas, .. periodo.Recusas];
        if (recusas.Length > 0 || periodo.Periodo is not { } resolvido)
        {
            return new EditalResolvido(null, recusas, periodo.Periodo);
        }

        Result<DadosEdital> dados = DadosEdital.Criar(edital.Numero, resolvido.Inicio, resolvido.Fim, documento.Id, conferidos.Aceitos);

        return new EditalResolvido(dados.Value, dados.Errors, resolvido);
    }

    private Task<Result<ResultadoConformidade>> AvaliarAsync(
        ProcessoSeletivo processo, string tipoProcessoCodigo, PeriodoDeInscricaoResolvido periodo, LeiturasDoCongelamento lidos, CancellationToken cancellationToken) =>
        conformidadeLegal.AvaliarAsync(
            processo, tipoProcessoCodigo, DadosEdital.DiaDeReferenciaLegal(periodo.Inicio, lidos.Fuso), lidos.Catalogo.DadosDeModalidade, cancellationToken);

}

internal sealed record EditalResolvido(DadosEdital? Dados, IReadOnlyList<FieldError> Recusas, PeriodoDeInscricaoResolvido? Periodo);

internal sealed record DocumentoConferido(
    ResultadoConformidade? Conformidade,
    IReadOnlyDictionary<string, TipoDeAtoCongelado> TiposDeAto,
    IReadOnlyList<FieldError> Causas);
