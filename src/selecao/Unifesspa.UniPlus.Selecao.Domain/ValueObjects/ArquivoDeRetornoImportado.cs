namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record ArquivoDeRetornoImportado
{
    public ArquivoDeRetornoImportado(string leiauteCodigo, string leiauteVersao, string leiauteHash, string arquivoHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(leiauteCodigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(leiauteVersao);
        if (!HashCanonicalComputer.IsValidHashShape(leiauteHash))
        {
            throw new ArgumentException("O hash do leiaute deve ser um SHA-256 em hexadecimal minúsculo.", nameof(leiauteHash));
        }
        if (!HashCanonicalComputer.IsValidHashShape(arquivoHash))
        {
            throw new ArgumentException("O hash do arquivo deve ser um SHA-256 em hexadecimal minúsculo.", nameof(arquivoHash));
        }
        LeiauteCodigo = leiauteCodigo;
        LeiauteVersao = leiauteVersao;
        LeiauteHash = leiauteHash;
        ArquivoHash = arquivoHash;
    }

    public string LeiauteCodigo { get; }
    public string LeiauteVersao { get; }
    public string LeiauteHash { get; }
    public string ArquivoHash { get; }
}
