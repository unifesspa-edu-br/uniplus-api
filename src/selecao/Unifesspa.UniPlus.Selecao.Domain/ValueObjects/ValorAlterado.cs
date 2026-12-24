namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O valor de um dado do cadastro da banca antes e depois de uma mudança; nulo quando o dado não está informado.</summary>
public sealed record ValorAlterado(DadoDaBanca Dado, string? Anterior, string? Novo)
{
    public bool Mudou => !string.Equals(Anterior, Novo, StringComparison.Ordinal);
}
