namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>Os códigos dos grupos e dos formulários que o documento enviou e a leitura não adotou.</summary>
internal sealed record PartesEnviadasSemAdocao(IReadOnlySet<string> Grupos, IReadOnlySet<string> Formularios)
{
    internal static PartesEnviadasSemAdocao Nenhuma { get; } = new(Conjunto([]), Conjunto([]));

    internal static PartesEnviadasSemAdocao Das(IEnumerable<string> grupos, IEnumerable<string> formularios) =>
        new(Conjunto(grupos), Conjunto(formularios));

    internal static PartesEnviadasSemAdocao Reunir(IEnumerable<PartesEnviadasSemAdocao> partes)
    {
        PartesEnviadasSemAdocao[] reunidas = [.. partes];
        return new(Conjunto(reunidas.SelectMany(static parte => parte.Grupos)), Conjunto(reunidas.SelectMany(static parte => parte.Formularios)));
    }

    private static HashSet<string> Conjunto(IEnumerable<string> codigos) => new(codigos, StringComparer.Ordinal);
}
