namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// O pedido de verificação de um documento a publicar. O arquivo que devolve um PDF gerado pelo sistema leva o tamanho e o
/// SHA-256 gravados do gerado, para que o verificador compare um com o outro; os demais documentos vão sem comparação.
/// </summary>
public static class PedidoDeVerificacaoDoDocumentoAPublicar
{
    public static async Task<PedidoDeVerificacaoDeArquivo> MontarAsync(
        DocumentoAPublicar documento, IDocumentoAPublicarRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(repository);
        PedidoDeVerificacaoDeArquivo pedido = PedidoDeVerificacaoDoArquivoEnviado.De(documento, DestinoDoResultado.DocumentosAPublicar);
        if (documento.ArquivoGeradoId is not { } geradoId)
            return pedido;
        DocumentoAPublicar? gerado = await repository.ObterPorIdAsync(geradoId, cancellationToken).ConfigureAwait(false);
        return pedido with { InicioEsperado = InicioDo(gerado, geradoId) };
    }

    private static InicioEsperado InicioDo(DocumentoAPublicar? gerado, Guid geradoId) =>
        gerado is { TamanhoBytes: { } tamanho, HashSha256: { } hash }
            ? new InicioEsperado(tamanho, hash)
            : throw new InvalidOperationException($"O arquivo gerado {geradoId} não tem o tamanho e o SHA-256 gravados.");
}
