namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

public sealed class FundamentosLegaisDoCatalogoTests
{
    [Fact]
    public void Itens_Regras_NaoCitamResolucaoRevogada()
    {
        RegraCatalogoSeed.Itens.Should().OnlyContain(item => !item.BaseLegal.Contains("532/2021"));
    }

    [Fact]
    public void Itens_ModalidadesSemeadas_NaoCitamResolucaoRevogada()
    {
        ModalidadeSeed.Itens.Should().OnlyContain(item => item.BaseLegal == null || !item.BaseLegal.Contains("532/2021"));
    }

    [Theory]
    [InlineData("AC_PCD", "Res. CONSEPE 967/2026, art. 1º")]
    [InlineData("AC_I", "Res. CONSEPE 967/2026, art. 2º, I")]
    [InlineData("AC_Q", "Res. CONSEPE 967/2026, art. 2º, II")]
    public void Itens_AcaoAfirmativa_CitaBaseLegalAtual(string codigo, string baseLegal)
    {
        ModalidadeSeed.Itens.Single(item => item.Codigo == codigo).BaseLegal.Should().Be(baseLegal);
    }
}
