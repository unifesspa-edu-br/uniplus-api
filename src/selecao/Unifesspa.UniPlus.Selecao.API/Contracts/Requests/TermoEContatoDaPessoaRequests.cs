namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

/// <summary>O contato da pessoa no processo.</summary>
public sealed record ContatoDaPessoaRequest(string? Telefone, string? Email)
{
    public override string ToString() => nameof(ContatoDaPessoaRequest);
}
