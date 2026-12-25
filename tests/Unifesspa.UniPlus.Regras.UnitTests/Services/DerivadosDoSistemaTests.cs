namespace Unifesspa.UniPlus.Regras.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;

public sealed class DerivadosDoSistemaTests
{
    [Theory]
    [InlineData("MAIOR_IDADE_MEMBRO_FAMILIA", "DATA_NASCIMENTO_MEMBRO_FAMILIA", true)]
    [InlineData("MAIOR_IDADE_MEMBRO_FAMILIA", "IDADE_MEMBRO_FAMILIA", true)]
    [InlineData("IDADE_MEMBRO_FAMILIA", "DATA_NASCIMENTO_MEMBRO_FAMILIA", true)]
    [InlineData("MAIOR_IDADE_MEMBRO_FAMILIA", "OUTRO_DADO", false)]
    [InlineData("OUTRO_DADO", "OUTRO_DADO", true)]
    [InlineData("OUTRO_DADO", "DATA_NASCIMENTO_MEMBRO_FAMILIA", false)]
    public void PodeSerCalculado_DependenciasConhecidas_ConsideraDerivacoesEncadeadas(string dado, string conhecido, bool esperado) =>
        DerivadosDoSistema.PodeSerCalculado(dado, d => d == conhecido).Should().Be(esperado);

    [Fact]
    public void Dependencias_IdadeNaDataDoEnvio_DependeDoNascimentoSemExigirDataDoProcesso()
    {
        DerivadosDoSistema.Dependencias["IDADE_NA_DATA_DO_ENVIO"].Should().Equal("DATA_NASCIMENTO");
        DerivadosDoSistema.DadosQueDependemDeData.Should().NotContain("IDADE_NA_DATA_DO_ENVIO");
    }

    [Fact]
    public void Dependencias_IdadeNoEnvioDaHabilitacao_DependeDoNascimentoSemExigirDataDoProcesso()
    {
        DerivadosDoSistema.Dependencias["IDADE_NO_ENVIO_DA_HABILITACAO"].Should().Equal("DATA_NASCIMENTO");
        DerivadosDoSistema.DadosQueDependemDeData.Should().NotContain("IDADE_NO_ENVIO_DA_HABILITACAO");
    }
}
