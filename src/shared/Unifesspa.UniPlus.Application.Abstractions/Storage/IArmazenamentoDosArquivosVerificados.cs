namespace Unifesspa.UniPlus.Application.Abstractions.Storage;

public interface IArmazenamentoDosArquivosVerificados
{
    Task<string> GerarUrlDeEnvioAsync(string chaveDeEnvio, string contentType, TimeSpan expiracao, CancellationToken cancellationToken = default);

    Task<string> GerarUrlDeLeituraAsync(string chaveDefinitiva, string nomeDoArquivo, TimeSpan expiracao, CancellationToken cancellationToken = default);

    Task RemoverAsync(string chaveDefinitiva, CancellationToken cancellationToken = default);
}
