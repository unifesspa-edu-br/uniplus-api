namespace Unifesspa.UniPlus.Application.Abstractions.Storage;

/// <summary>
/// Os termos assinados das bancas, em buckets e credencial próprios (ADR-0146): documento administrativo, separado dos
/// arquivos que o candidato envia.
/// </summary>
public interface IArmazenamentoDosTermosDaBanca
{
    bool Disponivel { get; }

    Task<string> GerarUrlDeEnvioAsync(string chaveDeEnvio, string contentType, TimeSpan expiracao, CancellationToken cancellationToken = default);

    Task<string> GerarUrlDeLeituraAsync(string chaveDefinitiva, string nomeDoArquivo, TimeSpan expiracao, CancellationToken cancellationToken = default);

    Task RemoverAsync(string chaveDefinitiva, CancellationToken cancellationToken = default);
}
