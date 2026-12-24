namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class UnidadeDasBancasDaEtapaNoModeloTests
{
    [Theory]
    [InlineData("unidade_das_bancas_origem_id")]
    [InlineData("unidade_das_bancas_codigo")]
    [InlineData("unidade_das_bancas_sigla")]
    [InlineData("unidade_das_bancas_nome")]
    public void Modelo_UnidadeDasBancas_AceitaNuloETemComentario(string nome)
    {
        ColunaDoModelo coluna = ModeloDaSelecao.Colunas("etapas_processo").Single(coluna => coluna.Nome == nome);

        coluna.Anulavel.Should().BeTrue();
        coluna.Comentario.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Modelo_UnidadeDasBancas_SoAceitaAsQuatroColunasJuntas() =>
        ModeloDaSelecao.SqlDaRestricao(typeof(EtapaProcesso), "ck_etapas_processo_unidade_das_bancas_completa").Should().Be(
            "num_nulls(unidade_das_bancas_origem_id, unidade_das_bancas_codigo, unidade_das_bancas_sigla, unidade_das_bancas_nome) IN (0, 4)");
}
