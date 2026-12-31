namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

/// <summary>A pessoa da portaria, pelo CPF.</summary>
public sealed record AtualizarEmailInstitucionalRequest(string? Cpf)
{
    public override string ToString() => nameof(AtualizarEmailInstitucionalRequest);
}
