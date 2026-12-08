namespace Unifesspa.UniPlus.Regras.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;

public sealed class CiclosDoGrafoTests
{
    [Fact]
    public void Independentes_SemCiclo_DevolveListaVazia() =>
        CiclosDoGrafo.Independentes(Grafo(("A", ["B"]), ("B", []))).Should().BeEmpty();

    [Fact]
    public void Independentes_UmCiclo_DevolveOMesmoCaminho()
    {
        Dictionary<string, IReadOnlyCollection<string>> grafo = Grafo(("A", ["B"]), ("B", ["A"]));
        CiclosDoGrafo.Independentes(grafo).Single().Should().Equal(GrafoDeDados.DetectarCiclo(grafo)!);
    }

    [Fact]
    public void Independentes_DoisCiclos_DevolveAmbos()
    {
        IReadOnlyList<IReadOnlyList<string>> ciclos = CiclosDoGrafo.Independentes(Grafo(("A", ["B"]), ("B", ["A"]), ("C", ["D"]), ("D", ["C"])));
        ciclos.Select(static ciclo => string.Join(",", ciclo)).Should().Equal("A,B,A", "C,D,C");
    }

    [Fact]
    public void Independentes_CiclosComParteEmComum_DevolveUmGrupo()
    {
        IReadOnlyList<IReadOnlyList<string>> ciclos = CiclosDoGrafo.Independentes(Grafo(("A", ["B", "C"]), ("B", ["A"]), ("C", ["A"])));
        ciclos.Select(static ciclo => string.Join(",", ciclo)).Should().Equal("A,B,A");
    }

    [Fact]
    public void Independentes_CicloDependeDeOutro_DevolveAmbos()
    {
        IReadOnlyList<IReadOnlyList<string>> ciclos = CiclosDoGrafo.Independentes(Grafo(("A", ["B", "C"]), ("B", ["A"]), ("C", ["D"]), ("D", ["C"])));
        ciclos.Select(static ciclo => string.Join(",", ciclo)).Should().Equal("A,B,A", "C,D,C");
    }

    [Fact]
    public void Independentes_Autocitacao_DevolveCiclo()
    {
        IReadOnlyList<IReadOnlyList<string>> ciclos = CiclosDoGrafo.Independentes(Grafo(("A", ["A"])));
        ciclos.Select(static ciclo => string.Join(",", ciclo)).Should().Equal("A,A");
    }

    private static Dictionary<string, IReadOnlyCollection<string>> Grafo(params (string No, string[] Citados)[] nos) =>
        nos.ToDictionary(static no => no.No, static no => (IReadOnlyCollection<string>)no.Citados, StringComparer.Ordinal);
}
