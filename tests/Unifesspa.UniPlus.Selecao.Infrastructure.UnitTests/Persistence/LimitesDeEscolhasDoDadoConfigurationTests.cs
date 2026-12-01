namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class LimitesDeEscolhasDoDadoConfigurationTests
{
    [Theory]
    [InlineData("ck_limites_de_escolhas_do_dado_minima", "quantidade_minima_de_escolhas >= 0")]
    [InlineData("ck_limites_de_escolhas_do_dado_maxima", "quantidade_maxima_de_escolhas >= 1")]
    [InlineData("ck_limites_de_escolhas_do_dado_intervalo", "quantidade_minima_de_escolhas <= quantidade_maxima_de_escolhas")]
    public void Restricao_Quantidade_ConfereIntervalo(string nome, string sql)
    {
        ModeloDaSelecao.SqlDaRestricao(typeof(LimitesDeEscolhasDoDado), nome).Should().Be(sql);
    }

    [Fact]
    public void Indice_ProcessoEDado_EhUnico()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice("limites_de_escolhas_do_dado", "ux_limites_de_escolhas_do_dado_processo_dado");

        indice.Unico.Should().BeTrue();
        indice.Colunas.Should().Equal("processo_seletivo_id", "codigo_do_dado");
    }
}
