namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

public sealed class FuncaoDeCadaRegraDoPreenchimentoDoCatalogoTests
{
    [Theory(DisplayName = "Toda regra de ocupação e de quadro do catálogo é conhecida pelo cálculo")]
    [InlineData(TipoRegra.RegraOcupacaoVagas)]
    [InlineData(TipoRegra.RegraQuadroRemanejamento)]
    public void Possui_CadaRegraDoCatalogo_EncontraFuncao(TipoRegra tipo)
    {
        var regras = RegraCatalogoSeed.Itens.Where(item => item.Tipo == tipo).ToList();
        regras.Should().NotBeEmpty();
        regras.Should().OnlyContain(regra => OcupacaoDaOferta.Possui(regra.Codigo, regra.Versao));
    }

    [Fact(DisplayName = "Das regras de momento do catálogo, a ocupação das vagas só conhece a do remanejamento na hora")]
    public void Possui_RegraDeMomento_SoNaHora() =>
        RegraCatalogoSeed.Itens.Where(static item => item.Tipo == TipoRegra.RegraMomentoRemanejamento)
            .Where(static regra => OcupacaoDaOferta.Possui(regra.Codigo, regra.Versao)).Select(static regra => regra.Codigo)
            .Should().Equal("REMANEJAMENTO_NA_HORA");
}
