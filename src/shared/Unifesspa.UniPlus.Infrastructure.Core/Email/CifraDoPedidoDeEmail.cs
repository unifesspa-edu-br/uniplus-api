namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

internal static partial class CifraDoPedidoDeEmail
{
    public static Task<byte[]> CifrarAsync(IUniPlusEncryptionService cifra, byte[] conteudo, ILogger logger, CancellationToken ct) =>
        ExecutarAsync(() => cifra.EncryptAsync(PedidoDeEmail.NomeDaChaveDeCifra, conteudo, ct), logger);

    public static Task<byte[]> DecifrarAsync(IUniPlusEncryptionService cifra, byte[] conteudo, ILogger logger, CancellationToken ct) =>
        ExecutarAsync(() => cifra.DecryptAsync(PedidoDeEmail.NomeDaChaveDeCifra, conteudo, ct), logger);

    private static async Task<T> ExecutarAsync<T>(Func<Task<T>> operacao, ILogger logger)
    {
        try { return await operacao().ConfigureAwait(false); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFalha(logger, ex.GetType().Name);
            throw new FalhaNaCifraDoPedidoDeEmailException();
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha na cifra do pedido de e-mail: {TipoDoErro}")]
    private static partial void LogFalha(ILogger logger, string tipoDoErro);
}
