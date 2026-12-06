namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

public sealed class CitacoesDosFormulariosTests
{
    [Fact]
    public void CitacaoInvalidaNosFormularios_CatalogoNulo_LancaExcecao()
    {
        Action conferir = () => CitacoesDosFormularios.CitacaoInvalidaNosFormularios([], [], [], [], [], null, null!);
        conferir.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("catalogo");
    }

    [Fact]
    public void DependenciasDasDerivacoes_CatalogoNulo_LancaExcecao()
    {
        Action consultar = () => CitacoesDosFormularios.DependenciasDasDerivacoes(null!, null!);
        consultar.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("catalogo");
    }
}
