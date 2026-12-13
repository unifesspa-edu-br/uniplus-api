namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class FaixaDeIntegrantesNoModeloTests
{
    [Theory]
    [InlineData("bancas_requeridas")]
    [InlineData("bancas_da_etapa")]
    public void Colunas_DasBancas_SaoAnulaveisEComentadas(string tabela)
    {
        string[] nomes = ["regra_deliberacao_integrantes", "minimo_de_integrantes", "maximo_de_integrantes", "tem_vice_presidente"];
        foreach (string nome in nomes)
        {
            ColunaDoModelo coluna = ModeloDaSelecao.Colunas(tabela).Single(c => c.Nome == nome);
            coluna.Anulavel.Should().BeTrue();
            coluna.Comentario.Should().NotBeNullOrWhiteSpace();
        }
    }

    [Theory]
    [InlineData(typeof(BancaRequerida), "bancas_requeridas")]
    [InlineData(typeof(BancaDaEtapa), "bancas_da_etapa")]
    public void Restricoes_DasBancas_RegistramAsRegras(Type entidade, string tabela)
    {
        string composicao = ModeloDaSelecao.SqlDaRestricao(entidade, $"ck_{tabela}_composicao_de_integrantes");
        composicao.Should().StartWith("regra_deliberacao_modo IS NULL OR ");
        composicao.Should().Contain("regra_deliberacao_integrantes IS NOT NULL AND minimo_de_integrantes IS NULL AND maximo_de_integrantes IS NULL")
            .And.Contain("regra_deliberacao_integrantes IS NULL AND minimo_de_integrantes IS NOT NULL AND maximo_de_integrantes IS NOT NULL");
    }

    [Theory]
    [InlineData(typeof(BancaRequerida), "bancas_requeridas")]
    [InlineData(typeof(BancaDaEtapa), "bancas_da_etapa")]
    public void Restricoes_LimitesEFormaDeDeliberar_RegistramAsRegras(Type entidade, string tabela)
    {
        string limites = ModeloDaSelecao.SqlDaRestricao(entidade, $"ck_{tabela}_limites_de_integrantes");
        string votacao = ModeloDaSelecao.SqlDaRestricao(entidade, $"ck_{tabela}_faixa_sem_votacao");
        limites.Should().StartWith("regra_deliberacao_modo IS NULL OR ");
        votacao.Should().StartWith("regra_deliberacao_modo IS NULL OR ");
        limites.Should().Contain("minimo_de_integrantes >= 1 AND maximo_de_integrantes >= minimo_de_integrantes");
        votacao.Should().Contain("regra_deliberacao_modo = 'ATO_INDIVIDUAL'");
        foreach (string campo in new[] { "quorum", "criterio", "desempate", "encerramento", "sem_unanimidade" })
        {
            votacao.Should().Contain($"regra_deliberacao_{campo} IS NULL");
        }
    }

    [Theory]
    [InlineData("bancas_requeridas")]
    [InlineData("bancas_da_etapa")]
    public void Restricoes_NomesDasBancas_NaoExcedemLimiteDoPostgresql(string tabela)
    {
        foreach (string sufixo in new[] { "composicao_de_integrantes", "limites_de_integrantes", "faixa_sem_votacao" })
        {
            $"ck_{tabela}_{sufixo}".Length.Should().BeLessThanOrEqualTo(63);
        }
    }
}
