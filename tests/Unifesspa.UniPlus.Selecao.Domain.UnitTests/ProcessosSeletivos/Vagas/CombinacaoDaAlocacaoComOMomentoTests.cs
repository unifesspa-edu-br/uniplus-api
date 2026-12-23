namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CombinacaoDaAlocacaoComOMomentoTests
{
    [Theory(DisplayName = "Só vale o par de versões já conferido")]
    [InlineData("v1", "v1", true)]
    [InlineData("v2", "v1", false)]
    [InlineData("v3", "v1", false)]
    [InlineData("v1", "v2", false)]
    public void Aceita_ParDeVersoes(string alocacao, string momento, bool aceita) =>
        CombinacaoDaAlocacaoComOMomento.Aceita(Regra("ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA", alocacao), Regra("REMANEJAMENTO_NA_HORA", momento)).Should().Be(aceita);

    private static ReferenciaRegra Regra(string codigo, string versao) => ReferenciaRegra.De(codigo, versao, new string('a', 64));
}
