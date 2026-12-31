namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Termina a geração de um documento do resultado: pronto, com falha ou descartado. Cada operação lê a linha do documento com trava e não
/// faz nada quando ela já foi terminada.
/// </summary>
public sealed class FimDaGeracaoDoDocumento(
    IGravacaoEmTransacaoCurta gravacao, IDocumentosDoResultadoRepository documentos, OrigensDoDocumento origens,
    ConferenciaDosDadosDoDocumento dados, GravacaoDosArquivosDoDocumento gravados, TimeProvider relogio)
{
    internal Task FalharAsync(Guid documentoId, FalhaNaGeracaoDoDocumento falha, CancellationToken cancellationToken) => gravacao.ExecutarAsync(
        async token => (await TravarEmGeracaoAsync(documentoId, token).ConfigureAwait(false))?.Falhar(falha), cancellationToken);

    internal Task DescartarAsync(Guid documentoId, CancellationToken cancellationToken) => gravacao.ExecutarAsync(
        async token => (await TravarEmGeracaoAsync(documentoId, token).ConfigureAwait(false))?.Descartar(), cancellationToken);

    /// <summary>Deixa o documento pronto com os arquivos, se os dados ainda são os do pedido; se mudaram, descarta-o.</summary>
    internal Task ConcluirAsync(DocumentoDoResultado pedido, IReadOnlyList<ArquivoGerado> arquivos, CancellationToken cancellationToken) =>
        gravacao.ExecutarAsync(token => ConcluirNaTransacaoAsync(pedido, arquivos, token), cancellationToken);

    // A trava da origem vem antes da linha do documento, a mesma ordem do pedido. O instante é lido depois das travas e da releitura dos
    // dados, que pode demorar.
    private async Task ConcluirNaTransacaoAsync(DocumentoDoResultado pedido, IReadOnlyList<ArquivoGerado> arquivos, CancellationToken cancellationToken)
    {
        await origens.Da(pedido.Origem).TravarFimAsync(pedido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (await TravarEmGeracaoAsync(pedido.Id, cancellationToken).ConfigureAwait(false) is not { } documento)
            return;
        if (await dados.ContinuamOsMesmosAsync(documento, cancellationToken).ConfigureAwait(false))
            await ConcluirComOsArquivosAsync(documento, arquivos, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        else
            documento.Descartar();
    }

    private async Task ConcluirComOsArquivosAsync(
        DocumentoDoResultado documento, IReadOnlyList<ArquivoGerado> arquivos, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyList<ArquivoAApagar>? remocoes = await gravados.RemocoesMarcadasAsync(arquivos, cancellationToken).ConfigureAwait(false);
        if (remocoes is not null && documento.Concluir(arquivos, instante))
            await gravados.ManterAsync(arquivos, remocoes, cancellationToken).ConfigureAwait(false);
        else
            documento.Falhar(FalhaNaGeracaoDoDocumento.TempoEsgotado);
    }

    private async Task<DocumentoDoResultado?> TravarEmGeracaoAsync(Guid documentoId, CancellationToken cancellationToken)
    {
        DocumentoDoResultado? documento = await documentos.ObterParaAlteracaoAsync(documentoId, cancellationToken).ConfigureAwait(false);
        return documento?.Situacao == SituacaoDoDocumentoDoResultado.EmGeracao ? documento : null;
    }
}
