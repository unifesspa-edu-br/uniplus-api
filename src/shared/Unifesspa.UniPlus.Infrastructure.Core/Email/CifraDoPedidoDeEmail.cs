namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

internal static partial class CifraDoPedidoDeEmail
{
    public static async Task<byte[]> CifrarAsync(IUniPlusEncryptionService cifra, byte[] conteudo, ILogger logger, CancellationToken ct)
    {
        try { return await cifra.EncryptAsync(PedidoDeEmail.NomeDaChaveDeCifra, conteudo, ct).ConfigureAwait(false); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFalha(logger, ex.GetType().Name);
            throw new FalhaNaCifraDoPedidoDeEmailException();
        }
    }

    public static async Task<byte[]> DecifrarAsync(IUniPlusEncryptionService cifra, byte[] conteudo, ILogger logger, CancellationToken ct)
    {
        try { return await cifra.DecryptAsync(PedidoDeEmail.NomeDaChaveDeCifra, conteudo, ct).ConfigureAwait(false); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFalha(logger, ex.GetType().Name);
            throw new FalhaNaCifraDoPedidoDeEmailException();
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha na cifra do pedido de e-mail: {TipoDoErro}")]
    private static partial void LogFalha(ILogger logger, string tipoDoErro);
}
