namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

public sealed class FuncaoDeCadaRegraDeEliminacaoDoCatalogoTests
{
    [Fact]
    public void Possui_CadaRegraDeEliminacaoDoCatalogo_EncontraFuncao()
    {
        var regras = RegraCatalogoSeed.Itens.Where(item => item.Tipo == TipoRegra.RegraEliminacao).ToList();
        regras.Should().NotBeEmpty();
        regras.Should().OnlyContain(regra => ApuracaoDasEliminacoes.Possui(regra.Codigo, regra.Versao));
    }
}
