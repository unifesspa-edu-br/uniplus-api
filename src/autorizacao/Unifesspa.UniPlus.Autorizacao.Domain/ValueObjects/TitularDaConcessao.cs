namespace Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

/// <summary>
/// A pessoa a quem a concessão se dá: a identidade do token e o e-mail institucional, que a revogação pede de volta para
/// confirmar a pessoa. O e-mail é obrigatório e fica normalizado em minúsculas.
/// </summary>
/// <param name="Pessoa">Emissor, <c>contaId</c> e nome de exibição do beneficiário.</param>
/// <param name="Email">E-mail institucional do beneficiário; obrigatório e válido.</param>
public sealed record TitularDaConcessao(Identidade Pessoa, string Email)
{
    /// <summary>O beneficiário; nunca nulo.</summary>
    public Identidade Pessoa { get; } = Pessoa ?? throw new ArgumentNullException(nameof(Pessoa));

    /// <summary>
    /// O e-mail normalizado. Faltar ou vir inválido é defeito de quem chama; a exceção não traz o valor recebido.
    /// </summary>
    public string Email { get; } = EmailDaPessoa.Normalizar(Email)
        ?? throw new ArgumentException("O e-mail do titular da concessão é obrigatório e deve ser válido.", nameof(Email));
}
