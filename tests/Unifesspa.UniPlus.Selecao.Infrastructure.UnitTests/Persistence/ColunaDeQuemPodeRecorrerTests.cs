namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

/// <summary>
/// A coluna de quem pode recorrer, na fase e na etapa: obrigatória, larga o bastante para o maior código e com a restrição que
/// só aceita os códigos das três opções. Não abre conexão: só o modelo.
/// </summary>
public sealed class ColunaDeQuemPodeRecorrerTests
{
    private const int LarguraDoCodigoDeContrato = 40;

    [Theory(DisplayName = "A coluna de quem pode recorrer é obrigatória e cabe o maior código das opções")]
    [InlineData("recursos_configurados_da_fase")]
    [InlineData("recursos_configurados_da_etapa")]
    public void Modelo_Coluna_EObrigatoriaECabeOMaiorCodigo(string tabela)
    {
        ColunaDoModelo coluna = ModeloDaSelecao.Colunas(tabela).Single(c => c.Nome == "quem_pode_recorrer");

        coluna.Anulavel.Should().BeFalse();
        coluna.LarguraMaxima.Should().Be(LarguraDoCodigoDeContrato);
        Enum.GetValues<QuemPodeRecorrer>().Select(static opcao => opcao.Codigo().Length).Max().Should().BeLessThanOrEqualTo(LarguraDoCodigoDeContrato);
    }

    [Theory(DisplayName = "A restrição da coluna de quem pode recorrer aceita só os códigos das três opções")]
    [InlineData(typeof(RegraRecursoFase), "ck_recursos_configurados_da_fase_quem_pode_recorrer")]
    [InlineData(typeof(RecursoDaEtapa), "ck_recursos_configurados_da_etapa_quem_pode_recorrer")]
    public void Modelo_Restricao_AceitaSoOsCodigosDasOpcoes(Type entidade, string restricao)
    {
        string sql = ModeloDaSelecao.SqlDaRestricao(entidade, restricao);

        sql.Should().StartWith("quem_pode_recorrer IN (");
        Enum.GetValues<QuemPodeRecorrer>().Should().OnlyContain(opcao => sql.Contains($"'{opcao.Codigo()}'", StringComparison.Ordinal));
    }
}
