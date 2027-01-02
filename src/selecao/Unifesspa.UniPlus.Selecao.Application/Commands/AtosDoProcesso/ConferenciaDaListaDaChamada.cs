namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.Interfaces;

using Services.DocumentosDoResultado;
using Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confere a lista do resultado de uma chamada, sem a qual nada se publica: gerada para a chamada e o item, ainda igual aos dados atuais, com
/// os arquivos disponíveis e cada PDF assinado. Não autoriza: quem chama já decidiu o acesso.
/// </summary>
public sealed class ConferenciaDaListaDaChamada(
    IDocumentosDoResultadoRepository documentosDoResultado, ConferenciaDoDocumentoNaPublicacao naPublicacao,
    ConferenciaDosArquivosDoResultado arquivos)
{
    internal async Task<ListaDoResultadoConferida> ConferirAsync(
        PublicarResultadoPreliminarDaChamadaCommand pedido, ChamadaLocalizada chamada, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DocumentoDoResultado? documento = pedido.DocumentoDoResultadoId is { } id
            ? await documentosDoResultado.ObterDaChamadaAsync(pedido.ProcessoSeletivoId, pedido.ChamadaId,
                chamada.Item.Identidade.Chave, id, cancellationToken).ConfigureAwait(false)
            : null;
        if (await naPublicacao.RecusaAsync(documento, instante, cancellationToken).ConfigureAwait(false) is { } recusa)
            return ListaDoResultadoConferida.Recusada(new FieldError(ConferenciaDaListaDoResultado.Campo, recusa));
        ListaDoResultadoConferida lista = await arquivos
            .ComOsArquivosAsync(documento!, pedido.ArquivosAssinados, cancellationToken).ConfigureAwait(false);
        return lista with { Recusas = [.. lista.Recusas, .. DoLimite(documento!)] };
    }

    /// <summary>O que na lista impediria publicar agora, sem depender do pedido; não trava nem grava.</summary>
    /// <param name="documento">A última lista pedida para a chamada, com os assinantes; nulo quando nenhuma foi pedida.</param>
    internal async Task<IReadOnlyList<DomainError>> ImpedimentosAsync(
        DocumentoDoResultado? documento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (await naPublicacao.RecusaAsync(documento, instante, cancellationToken).ConfigureAwait(false) is { } recusa)
            return [recusa];
        DomainError? dosArquivos = await arquivos.RecusaPorArquivoApagadoAsync(documento!, cancellationToken).ConfigureAwait(false)
            ?? await naPublicacao.RecusaPorFaltaDeAssinadoAsync(documento!, cancellationToken).ConfigureAwait(false);
        IEnumerable<DomainError> daLista = dosArquivos is null ? [] : [dosArquivos];
        return [.. daLista, .. DoLimite(documento!).Select(static excesso => excesso.Error)];
    }

    private static FieldError[] DoLimite(DocumentoDoResultado documento) =>
        documento.Arquivos.Count > PedidoDosDocumentosDoAto.QuantidadeMaximaDeAnexos
            ? [new(ConferenciaDaListaDoResultado.Campo, ConferenciaDaListaDoResultado.AnexosDemais)]
            : [];
}
