namespace Unifesspa.UniPlus.Selecao.Domain.Portarias;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A conta que consta numa portaria; o nome e os demais dados da pessoa não são lidos.</summary>
public sealed record PessoaCitada(Guid PessoaDaPortariaId, PessoaDaBanca Pessoa)
{
    public override string ToString() => nameof(PessoaCitada);
}
