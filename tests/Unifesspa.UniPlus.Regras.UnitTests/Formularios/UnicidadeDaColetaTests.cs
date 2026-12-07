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

    private static ItemDoGrafo Item(string codigo, int ordem) => new(codigo, ordem, null, []);
}
