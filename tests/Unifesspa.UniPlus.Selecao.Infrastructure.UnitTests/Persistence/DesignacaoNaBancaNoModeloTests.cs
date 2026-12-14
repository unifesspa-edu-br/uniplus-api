namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class DesignacaoNaBancaNoModeloTests
{
    [Fact]
    public void Modelo_DaDesignacao_MapeiaPessoaEConcorrencia()
    {
        ModeloDaSelecao.Colunas("designacoes_na_banca").Select(coluna => coluna.Nome)
            .Should().Contain(["pessoa_emissor", "pessoa_conta_id", "pessoa_nome", "xmin"]);
        ModeloDaSelecao.Propriedade(typeof(DesignacaoNaBanca), "Version").IsConcurrencyToken.Should().BeTrue();
    }

    [Fact]
    public void Modelo_DaPortaria_ExigeNumeroUnicoPorProcesso()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice("portarias_de_designacao", "ux_portarias_de_designacao_processo_numero");
        indice.Unico.Should().BeTrue();
        indice.Colunas.Should().Equal("processo_seletivo_id", "numero");
    }
}
