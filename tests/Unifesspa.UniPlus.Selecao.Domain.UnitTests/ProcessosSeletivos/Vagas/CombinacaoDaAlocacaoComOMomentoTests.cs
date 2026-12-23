namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CombinacaoDaAlocacaoComOMomentoTests
{
    [Theory(DisplayName = "Só vale o par de regras já conferido")]
    [InlineData("v1", "REMANEJAMENTO_NA_HORA", "v1", true)]
    [InlineData("v2", "REMANEJAMENTO_NA_HORA", "v1", false)]
    [InlineData("v3", "REMANEJAMENTO_NA_HORA", "v1", false)]
    [InlineData("v1", "REMANEJAMENTO_NA_HORA", "v2", false)]
    [InlineData("v2", "REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO", "v1", true)]
    [InlineData("v1", "REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO", "v1", false)]
    [InlineData("v2", "REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO", "v2", false)]
    public void Aceita_ParDeRegras(string alocacao, string momento, string versaoDoMomento, bool aceita) =>
        CombinacaoDaAlocacaoComOMomento.Aceita(Regra("ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA", alocacao), Regra(momento, versaoDoMomento)).Should().Be(aceita);

    private static ReferenciaRegra Regra(string codigo, string versao) => ReferenciaRegra.De(codigo, versao, new string('a', 64));
}
