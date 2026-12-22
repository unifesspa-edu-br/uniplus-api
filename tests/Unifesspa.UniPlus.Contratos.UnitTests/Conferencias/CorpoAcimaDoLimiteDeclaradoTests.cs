namespace Unifesspa.UniPlus.Contratos.UnitTests.SolutionRules;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using TestSupport;

public sealed class CorpoAcimaDoLimiteDeclaradoTests
{
    [Fact(DisplayName = "Toda operação publicada com corpo declara o 413 do limite, em application/problem+json")]
    public void Toda_OperacaoComCorpoDeclara413DoLimite()
    {
        string[] semDeclaracao =
        [
            .. OperacoesComCorpo()
                .Where(static item => !OperacoesDosContratos.DeclaraProblema(item.Operacao, "413"))
                .Select(static item => item.Identidade),
        ];

        semDeclaracao.Should().BeEmpty("o limite do corpo vale para toda operação que recebe corpo");
    }

    [Fact(DisplayName = "Os documentos publicados têm ao menos uma operação com corpo")]
    public void DocumentosPublicados_TemOperacaoComCorpo()
    {
        OperacoesComCorpo().Should().NotBeEmpty("sem operação com corpo a conferência não confere nada");
    }

    private static IEnumerable<(string Identidade, JsonObject Operacao)> OperacoesComCorpo() =>
        OperacoesDosContratos.Todas().Where(static item => item.Operacao.ContainsKey("requestBody"));
}
