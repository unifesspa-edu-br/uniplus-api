namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As bancas que publicam saem só pela chave que o processo declara; a identidade da banca nunca sai.</summary>
internal static class ProjecaoDasBancasQuePublicam
{
    /// <summary>As chaves na ordem da lista, ou nulo quando a lista está vazia, para o campo não aparecer na resposta.</summary>
    internal static IReadOnlyList<string>? Chaves(IEnumerable<ChaveLocal> chaves)
    {
        string[] lidas = [.. chaves.Select(static chave => chave.Valor)];
        return lidas.Length == 0 ? null : lidas;
    }
}
