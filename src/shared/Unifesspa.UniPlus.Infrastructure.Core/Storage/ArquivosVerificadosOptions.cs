namespace Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class ArquivosVerificadosOptions
{
    public const string SectionName = "ArquivosDoCandidato";

    public string AccessKey { get; init; } = string.Empty;

    public string SecretKey { get; init; } = string.Empty;

    public string BucketDeEnvio { get; init; } = string.Empty;

    public string BucketDefinitivo { get; init; } = string.Empty;

    internal static bool SaoValidas(ArquivosVerificadosOptions opcoes) =>
        !string.IsNullOrWhiteSpace(opcoes.BucketDeEnvio)
        && !string.IsNullOrWhiteSpace(opcoes.BucketDefinitivo)
        && !string.IsNullOrWhiteSpace(opcoes.AccessKey)
        && !string.IsNullOrWhiteSpace(opcoes.SecretKey);
}
