namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Contratos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

/// <summary>
/// A conferência da retificação mostra a lista de partes alteradas com o nome e o ponteiro de cada uma; o contrato
/// descreve o que cada campo diz, para quem lê a resposta sem conhecer o código.
/// </summary>
public sealed class ParteAlteradaNaOpenApiTests
{
    private static readonly JsonNode Baseline = JsonNode.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Contratos", "openapi.selecao.json")))!;

    private static JsonObject Componentes => Baseline["components"]!["schemas"]!.AsObject();

    [Fact(DisplayName = "A parte alterada descreve o código, o nome e o ponteiro")]
    public void ParteAlterada_DescreveCodigoNomeEPonteiro()
    {
        JsonObject parte = Componentes["ParteAlterada"]!["properties"]!.AsObject();

        parte["codigo"]!["description"]!.GetValue<string>().Should().Be("Assunto da parte, com os mesmos códigos da lista de pendências da publicação. Partes diferentes podem ter o mesmo código.");
        parte["nome"]!["description"]!.GetValue<string>().Should().Be("Nome da parte alterada, para exibição.");
        parte["ponteiro"]!["description"]!.GetValue<string>().Should().Be("Lugar da parte no documento (RFC 6901). A retirada da ordem de remanejamento aponta o preenchimento das vagas.");
    }
}
