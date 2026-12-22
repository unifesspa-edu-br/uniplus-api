namespace Unifesspa.UniPlus.Contratos.UnitTests.SolutionRules;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using TestSupport;

public sealed class PrecondicaoObrigatoriaDeclaradaTests
{
    private static readonly string[] RecusasDaPrecondicao = ["400", "412", "428"];

    [Fact(DisplayName = "Toda operação publicada com If-Match obrigatório declara o 400, o 412 e o 428, em application/problem+json")]
    public void Toda_OperacaoComIfMatchObrigatorioDeclaraAsRecusas()
    {
        string[] semDeclaracao =
        [
            .. OperacoesComIfMatchObrigatorio().SelectMany(static item => RecusasDaPrecondicao
                .Where(status => !OperacoesDosContratos.DeclaraProblema(item.Operacao, status))
                .Select(status => $"{item.Identidade} sem {status}")),
        ];

        semDeclaracao.Should().BeEmpty("a versão obrigatória pode faltar, vir malformada ou estar desatualizada");
    }

    [Fact(DisplayName = "Os documentos publicados têm ao menos uma operação com If-Match obrigatório")]
    public void DocumentosPublicados_TemOperacaoComIfMatchObrigatorio()
    {
        OperacoesComIfMatchObrigatorio().Should().NotBeEmpty("sem operação com If-Match obrigatório a conferência não confere nada");
    }

    private static IEnumerable<(string Identidade, JsonObject Operacao)> OperacoesComIfMatchObrigatorio() =>
        OperacoesDosContratos.Todas().Where(static item => item.Operacao["parameters"] is JsonArray parametros && parametros.Any(EhIfMatchObrigatorio));

    private static bool EhIfMatchObrigatorio(JsonNode? parametro) =>
        parametro?["in"]?.GetValue<string>() == "header"
        && string.Equals(parametro["name"]?.GetValue<string>(), "If-Match", StringComparison.OrdinalIgnoreCase)
        && parametro["required"]?.GetValue<bool>() == true;
}
