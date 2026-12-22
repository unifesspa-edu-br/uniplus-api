namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

public sealed class FuncaoDeCadaRegraDoPreenchimentoDoCatalogoTests
{
    [Theory(DisplayName = "Toda regra de ocupação, de quadro e de momento do catálogo é conhecida pelo cálculo")]
    [InlineData(TipoRegra.RegraOcupacaoVagas)]
    [InlineData(TipoRegra.RegraQuadroRemanejamento)]
    [InlineData(TipoRegra.RegraMomentoRemanejamento)]
    public void Possui_CadaRegraDoCatalogo_EncontraFuncao(TipoRegra tipo)
    {
        var regras = RegraCatalogoSeed.Itens.Where(item => item.Tipo == tipo).ToList();
        regras.Should().NotBeEmpty();
        regras.Should().OnlyContain(regra => OcupacaoDaOferta.Possui(regra.Codigo, regra.Versao));
    }
}
