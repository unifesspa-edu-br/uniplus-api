namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record PessoaDaBanca
{
    public const int MaximoDeCaracteres = 255;
    public string Emissor { get; private init; } = null!;
    public string ContaId { get; private init; } = null!;
    public string? Nome { get; private init; }

    private PessoaDaBanca() { }

    public PessoaDaBanca(string emissor, string contaId, string? nome = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(emissor);
        ArgumentException.ThrowIfNullOrWhiteSpace(contaId);
        if (emissor.Length > MaximoDeCaracteres || contaId.Length > MaximoDeCaracteres ||
            emissor.Contains('\0', StringComparison.Ordinal) || contaId.Contains('\0', StringComparison.Ordinal))
        {
            throw new ArgumentException("A identificação da pessoa é inválida.", nameof(emissor));
        }

        Emissor = emissor;
        ContaId = contaId;
        string? aparado = nome?.Trim();
        Nome = string.IsNullOrEmpty(aparado) || aparado.Contains('\0', StringComparison.Ordinal) ? null : aparado[..Math.Min(aparado.Length, MaximoDeCaracteres)];
    }
}
