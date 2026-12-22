namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

public sealed class FuncaoDeCadaRegraDoAcrescimoDoCatalogoTests
{
    [Fact]
    public void Possui_CadaRegraDoAcrescimoDoCatalogo_EncontraFuncao()
    {
        var regras = RegraCatalogoSeed.Itens.Where(item => item.Tipo == TipoRegra.RegraFada).ToList();
        regras.Should().NotBeEmpty();
        regras.Should().OnlyContain(regra => CalculoDaNotaFinal.Possui(regra.Codigo, regra.Versao));
    }
}
