namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class RemocaoDeArquivosPendentesVencidos(
    IDocumentoAPublicarRepository documentosAPublicar,
    IModeloDeDocumentoRepository modelosDeDocumento,
    IDocumentoDaInscricaoRepository documentosDaInscricao,
    IArquivoArmazenadoStorage storage,
    RemocaoDeEnviosPendentesVencidos remocaoDeEnvios,
    RemocaoDosArquivosAApagar remocaoDosArquivos)
{
    public async Task<int> ExecutarAsync(CancellationToken cancellationToken)
    {
        FonteDeEnviosPendentes[] fontes =
        [
            new(documentosAPublicar, static (_, _) => Task.CompletedTask),
            new(modelosDeDocumento, storage.RemoverAsync),
            new(documentosDaInscricao, static (_, _) => Task.CompletedTask),
        ];
        int removidos = await remocaoDeEnvios.RemoverAsync(fontes, cancellationToken).ConfigureAwait(false);
        await remocaoDosArquivos.RemoverAsync(cancellationToken).ConfigureAwait(false);
        return removidos;
    }
}
