namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>As listas identificam as pessoas só pelo número de inscrição.</summary>
public sealed record SemNome : FormaDoNomePublico
{
    internal override string? NomePublico(string? nomeDeExibicao) => null;
}
