namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

public sealed class ComparacaoDeCadaCriterioDeDesempateDoCatalogoTests
{
    [Fact(DisplayName = "Todo critério de desempate do catálogo tem comparação")]
    public void Possui_CadaCriterioDeDesempateDoCatalogo_EncontraComparacao()
    {
        var regras = RegraCatalogoSeed.Itens.Where(item => item.Tipo == TipoRegra.CriterioDesempate).ToList();
        regras.Should().NotBeEmpty();
        regras.Should().OnlyContain(regra => ComparacoesDoDesempate.Possui(regra.Codigo, regra.Versao));
    }
}
