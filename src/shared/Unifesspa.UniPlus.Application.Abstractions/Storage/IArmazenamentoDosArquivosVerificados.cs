namespace Unifesspa.UniPlus.Application.Abstractions.Storage;

public interface IArmazenamentoDosArquivosVerificados
{
    Task<string> GerarUrlDeEnvioAsync(string chaveDeEnvio, string contentType, TimeSpan expiracao, CancellationToken cancellationToken = default);

    Task<string> GerarUrlDeLeituraAsync(string chaveDefinitiva, string nomeDoArquivo, TimeSpan expiracao, CancellationToken cancellationToken = default);

    Task RemoverAsync(string chaveDefinitiva, CancellationToken cancellationToken = default);

    /// <summary>Grava no armazenamento definitivo um arquivo que o próprio sistema gerou.</summary>
    /// <exception cref="ArgumentException">A chave não aponta para um anexo do resultado.</exception>
    Task GravarAsync(string chave, ReadOnlyMemory<byte> conteudo, string tipoDeMidia, CancellationToken cancellationToken = default);
}
