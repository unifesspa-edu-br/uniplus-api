namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Storage;

public sealed record RemoverArquivoDoModelo(string ChaveDefinitiva);

public static class RemoverArquivoDoModeloHandler
{
    public static Task Handle(RemoverArquivoDoModelo mensagem, IArmazenamentoDosArquivosVerificados storage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(storage);
        return storage.RemoverAsync(mensagem.ChaveDefinitiva, cancellationToken);
    }
}
