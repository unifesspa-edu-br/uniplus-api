namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record PessoaDaBanca
{
    public const int MaximoDeCaracteres = 255;
    public string Emissor { get; private init; } = null!;
    public string ContaId { get; private init; } = null!;
    public string? Nome { get; private init; }

    private PessoaDaBanca() { }

    public static bool IdentificadorValido(string? identificador) =>
        !string.IsNullOrWhiteSpace(identificador) && identificador.Length <= MaximoDeCaracteres &&
        !identificador.Contains('\0', StringComparison.Ordinal);

    public PessoaDaBanca(string emissor, string contaId, string? nome = null)
    {
        if (!IdentificadorValido(emissor) || !IdentificadorValido(contaId))
        {
            throw new ArgumentException("A identificação da pessoa é inválida.", nameof(emissor));
        }

        Emissor = emissor;
        ContaId = contaId;
        string? aparado = nome?.Trim();
        Nome = string.IsNullOrEmpty(aparado) || aparado.Contains('\0', StringComparison.Ordinal) ? null : aparado[..Math.Min(aparado.Length, MaximoDeCaracteres)];
    }

    public override string ToString() => nameof(PessoaDaBanca);

    // A pessoa é a conta no emissor. O nome fica fora: a mesma conta pode chegar com grafias diferentes.
    internal bool EhAMesmaPessoaQue(PessoaDaBanca outra) => EhAConta(outra.Emissor, outra.ContaId);

    internal bool EhAConta(string? emissor, string? contaId) =>
        string.Equals(Emissor, emissor, StringComparison.Ordinal) && string.Equals(ContaId, contaId, StringComparison.Ordinal);
}
