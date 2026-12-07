namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;

public sealed class PosicaoDaPaginaRepetidaTests
{
    [Fact]
    public void PosicaoDaPagina_CodigoTambemEmPaginaAnterior_NaoPresumeQueItemEhPosterior()
    {
        PaginaDoGrafo anterior = new("DADOS", 1, []);
        PaginaDoGrafo posterior = new("DADOS", 2, []);
        ItemDoGrafo item = new("ITEM", 0, "DADOS", []);
        GrafoDoFormulario.PosicaoDaPagina(posterior, [anterior, posterior], [item])
            .Should().Be(DependenciasDoFormulario.PosicaoDosTermos);
    }
}
