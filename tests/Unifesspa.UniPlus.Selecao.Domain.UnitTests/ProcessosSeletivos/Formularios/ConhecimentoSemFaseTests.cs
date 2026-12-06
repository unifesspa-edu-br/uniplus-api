namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

public sealed class ConhecimentoSemFaseTests
{
    private static FormularioDeclarado Formulario(string codigo, bool obrigatorio) =>
        new(CodigoDoFormulario.Criar(codigo).Value!, null, obrigatorio);

    private static ConhecimentoDosDados Conhecimento(FormularioDeclarado formulario)
    {
        FormularioDeclarado obrigatorio = Formulario("OBRIGATORIO", true);
        FormularioDeclarado facultativo = Formulario("FACULTATIVO", false);
        CatalogoDosDadosCitados catalogo = new(
            new Dictionary<string, string> { ["posterior"] = "HABILITACAO", ["declarado"] = "HABILITACAO" },
            ["declarado"], new Dictionary<string, IReadOnlyCollection<string>> { ["derivado"] = ["ausente"] });
        return new([ColetaDeTeste.Coleta(formulario, "proprio"), ColetaDeTeste.Coleta(obrigatorio, "obrigatorio"),
            ColetaDeTeste.Coleta(facultativo, "facultativo")], catalogo, []);
    }

    [Theory]
    [InlineData("proprio", ConhecimentoDoDadoNoPonto.Conhecido)]
    [InlineData("obrigatorio", ConhecimentoDoDadoNoPonto.Conhecido)]
    [InlineData("posterior", ConhecimentoDoDadoNoPonto.Conhecido)]
    [InlineData("facultativo", ConhecimentoDoDadoNoPonto.RespostaNaoAlcancada)]
    [InlineData("declarado", ConhecimentoDoDadoNoPonto.ForaDoProcesso)]
    [InlineData("ausente", ConhecimentoDoDadoNoPonto.ForaDoProcesso)]
    [InlineData("derivado", ConhecimentoDoDadoNoPonto.DependenciaDesconhecida)]
    public void NoFormularioSemFase_ConformeOrigemEDependencias_RetornaConhecimento(string dado, ConhecimentoDoDadoNoPonto esperado)
    {
        FormularioDeclarado formulario = Formulario("DESTINO", false);
        Conhecimento(formulario).NoFormularioSemFase(dado, formulario).Should().Be(esperado);
    }

    [Fact]
    public void ConhecidosAntesDoFormularioSemFase_ComFormulariosObrigatorioEFacultativo_IncluiSomenteOutroObrigatorio()
    {
        FormularioDeclarado formulario = Formulario("DESTINO", false);
        Conhecimento(formulario).ConhecidosAntesDoFormularioSemFase(formulario).Should().BeEquivalentTo("obrigatorio");
    }
}
