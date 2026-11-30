namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

public sealed class PrazoNaExportacaoTests
{
    [Fact]
    public void Projetar_PrazoDeclaradoEHeranca_ExportaSomenteDeclaracao()
    {
        JsonObject congelado = JsonNode.Parse("""{ "formularios": [{ "codigo": "INSCRICAO", "inicioDoEnvio": "2026-03-01T00:00:00Z", "fimDoEnvio": null, "prazoDeEnvio": { "inicio": "2026-03-01T00:00:00Z", "fim": "2026-03-20T00:00:00Z" } }] }""")!.AsObject();
        FormaDoNo campo = new([], ["string"], false, null, () => new Dictionary<string, FormaDoNo>(), () => null);
        FormaDoNo item = new([], ["object"], false, null, () => new Dictionary<string, FormaDoNo>
        {
            ["codigo"] = campo,
            ["inicioDoEnvio"] = campo,
            ["fimDoEnvio"] = campo,
        }, () => null);
        FormaDoNo lista = new([], ["array"], false, null, () => new Dictionary<string, FormaDoNo>(), () => item);
        JsonNode formulario = ProjecaoDeFormularios.Projetar(congelado, lista, new ChavesDoDocumentoCongelado(congelado))![0]!;
        formulario["inicioDoEnvio"]!.GetValue<string>().Should().Be("2026-03-01T00:00:00Z");
        formulario.AsObject().ContainsKey("fimDoEnvio").Should().BeFalse();
        formulario.AsObject().ContainsKey("prazoDeEnvio").Should().BeFalse();
    }
}
