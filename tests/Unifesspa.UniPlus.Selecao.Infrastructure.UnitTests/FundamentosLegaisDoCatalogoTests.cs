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

    [Theory]
    [InlineData("ELIMINACAO_CORTE_EM_AREA", "51f955af938952330e249040a54e61f311b217bb265cf9875e6f06dfeefc9813")]
    [InlineData("ELIMINACAO_ZERO_EM_AREA", "4b10a49dc7c34b3cafa6cd5e29b72bab6c7c8be9abb5731a2f02f800ecbb2137")]
    public void Itens_EliminacaoPorArea_PreservamVersaoAnteriorEAdotamNovaBase(string codigo, string hash)
    {
        RegraCatalogoSeedItem[] regras = RegraCatalogoSeed.Itens.Where(item => item.Codigo == codigo).ToArray();
        RegraCatalogoSeedItem v1 = regras.Single(item => item.Versao == RegraCatalogoSeed.VersaoV1);
        RegraCatalogoSeedItem v2 = regras.Single(item => item.Versao == RegraCatalogoSeed.VersaoV2);
        v1.ComputarHash().Should().Be(hash);
        v2.BaseLegal.Should().Contain("966/2026");
        v2.Tipo.Should().Be(v1.Tipo);
        v2.DeclaracaoDaRegraJson.Should().Be(v1.DeclaracaoDaRegraJson);
        v2.InvariantesJson.Should().Be(v1.InvariantesJson);
        regras.Where(item => item.BaseLegal.Contains("805/2024")).Should().ContainSingle().Which.Should().Be(v1);
    }
}
