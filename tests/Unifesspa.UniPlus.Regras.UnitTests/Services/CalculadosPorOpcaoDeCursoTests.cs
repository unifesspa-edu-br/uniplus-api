namespace Unifesspa.UniPlus.Regras.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;

public sealed class CalculadosPorOpcaoDeCursoTests
{
    [Fact]
    public void CalculadosPorOpcaoDeCurso_ModalidadeDaSegundaOpcao_IncluiODado()
    {
        DerivadosDoSistema.CalculadosPorOpcaoDeCurso.Should().ContainSingle()
            .Which.Should().Be("MODALIDADE_SEGUNDA_OPCAO");
    }
}
