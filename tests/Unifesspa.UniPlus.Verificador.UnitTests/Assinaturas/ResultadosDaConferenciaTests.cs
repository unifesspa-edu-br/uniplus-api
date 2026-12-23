namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas;

public sealed class ResultadosDaConferenciaTests
{
    [Fact(DisplayName = "Assinatura não íntegra sem defeito não pode ser criada")]
    public void NaoIntegraSemDefeito_Lanca() =>
        FluentActions.Invoking(static () => ResultadoDaAssinaturaDigital.NaoIntegra([])).Should().Throw<ArgumentException>();

    [Fact(DisplayName = "Certificado recusado sem recusa não pode ser criado")]
    public void RecusadoSemRecusa_Lanca() =>
        FluentActions.Invoking(static () => ResultadoDoCertificado.Recusado([])).Should().Throw<ArgumentException>();

    [Fact(DisplayName = "Certificado aceito não tem recusa, e o recusado traz as que recebeu")]
    public void ResultadoDoCertificado_DizSeFoiAceito()
    {
        ResultadoDoCertificado recusado = ResultadoDoCertificado.Recusado([RecusaDoCertificado.ForaDaValidade]);

        ResultadoDoCertificado.Aceito.FoiAceito.Should().BeTrue();
        ResultadoDoCertificado.Aceito.Recusas.Should().BeEmpty();
        recusado.FoiAceito.Should().BeFalse();
        recusado.Recusas.Should().Equal(RecusaDoCertificado.ForaDaValidade);
    }
}
