namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;

public sealed class UnicidadeDaColetaTests
{
    [Fact]
    public void ConferirUnicidade_CodigosEOrdensRepetidos_AcumulaNaOrdem()
    {
        ItemDoGrafo[] itens = [Item("A", 0), Item("A", 0), Item("B", 1), Item("B", 2)];
        IReadOnlyList<FieldError> erros = GrafoDoFormulario.ConferirUnicidade(itens, [], new HashSet<string>(), new Dictionary<string, IReadOnlyCollection<string>>());
        erros.Select(static e => (e.Error.Code, e.Field, e.Origem)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null, "A"), (GrafoFormularioErrorCodes.OrdemDuplicada, null, null),
            (GrafoFormularioErrorCodes.DadoDuplicado, null, "B"));
    }

    [Fact]
    public void ValidarColeta_CodigoEOrdemRepetidos_MantemPrimeiraRecusa()
    {
        ItemDoGrafo[] itens = [Item("A", 0), Item("A", 0)];
        DomainError? erro = GrafoDoFormulario.ValidarColeta(itens, [], new HashSet<string>(), new Dictionary<string, IReadOnlyCollection<string>>());
        erro!.Code.Should().Be(GrafoFormularioErrorCodes.DadoDuplicado);
    }

    [Fact]
    public void Dependencias_ItensRepetidos_NaoLancaExcecao()
    {
        ItemDoGrafo item = Item("A", 0);
        Action conferir = () => GrafoDoFormulario.Dependencias([item, item], new HashSet<string>(), new Dictionary<string, IReadOnlyCollection<string>>());
        conferir.Should().NotThrow();
    }

    [Fact]
    public void ConferirUnicidade_OrdensRepetidasEmCadaGrupo_RecusaCadaValorUmaVez()
    {
        ItemDoGrafo[] itens = [Item("A", 0), Item("B", 0), Item("C", 0), Item("D", 1), Item("E", 1)];
        GrupoDoGrafo grupo = new("grupo!", 2, null, [], [Item("F", 0), Item("G", 0), Item("H", 1), Item("I", 1)]);
        IReadOnlyList<FieldError> erros = GrafoDoFormulario.ConferirUnicidade(itens, [grupo], new HashSet<string>(), new Dictionary<string, IReadOnlyCollection<string>>());
        erros.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, GrafoFormularioErrorCodes.OrdemDuplicada), (null, GrafoFormularioErrorCodes.OrdemDuplicada),
            (null, GrafoFormularioErrorCodes.OrdemDuplicada), (null, GrafoFormularioErrorCodes.OrdemDuplicada));
        erros.Skip(2).Should().OnlyContain(static e => e.Error.Message.Contains("em um grupo", StringComparison.Ordinal)
            && !e.Error.Message.Contains("grupo!", StringComparison.Ordinal));
    }

    [Fact]
    public void ConferirUnicidade_GruposComMesmoCodigoEOrdemRepetida_RecusaOrdemUmaVez()
    {
        GrupoDoGrafo primeiro = new("GRUPO", 0, null, [], [Item("A", 0), Item("B", 0)]);
        GrupoDoGrafo segundo = new("GRUPO", 1, null, [], [Item("C", 0), Item("D", 0)]);
        IReadOnlyList<FieldError> erros = GrafoDoFormulario.ConferirUnicidade([], [primeiro, segundo], new HashSet<string>(), new Dictionary<string, IReadOnlyCollection<string>>());
        erros.Select(static e => (e.Field, e.Error.Code, e.Origem)).Should().Equal(
            (null, GrafoFormularioErrorCodes.OrdemDuplicada, null), (null, GrafoFormularioErrorCodes.DadoDuplicado, "GRUPO"));
    }

    [Fact]
    public void ConferirUnicidade_GruposDeCodigosDiferentesComOrdemRepetida_RecusaCadaGrupo()
    {
        GrupoDoGrafo primeiro = new("GRUPO_A", 0, null, [], [Item("A", 0), Item("B", 0)]);
        GrupoDoGrafo segundo = new("GRUPO_B", 1, null, [], [Item("C", 0), Item("D", 0)]);
        IReadOnlyList<FieldError> erros = GrafoDoFormulario.ConferirUnicidade([], [primeiro, segundo], new HashSet<string>(), new Dictionary<string, IReadOnlyCollection<string>>());
        erros.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, GrafoFormularioErrorCodes.OrdemDuplicada), (null, GrafoFormularioErrorCodes.OrdemDuplicada));
    }

    private static ItemDoGrafo Item(string codigo, int ordem) => new(codigo, ordem, null, []);
}
