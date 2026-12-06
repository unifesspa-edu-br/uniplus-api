namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

public sealed class InteiroForaDoLimiteTests
{
    [Fact]
    public void Ler_InteiroAcimaDeInt32_ValorFicaAusenteOuSegueComoTexto()
    {
        JsonObject documento = JsonNode.Parse("""{"valor":2147483648}""")!.AsObject();

        LeituraDoJsonDoDocumento.Valor<int>(documento, "valor").Should().BeNull();
        string? texto = LeituraDoJsonDoDocumento.NumeroComoTexto(documento, "valor");
        texto.Should().Be("2147483648");
        NumeroDoDocumento.TentarInteiro(texto!, out _).Should().BeFalse();
    }
}
