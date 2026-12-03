namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class OpcoesDeCursoNaImportacaoTests(CascadingFixture fixture)
{
    private const string Conta = "conta-opcoes-curso-teste";
    private const string Documento = """
        {
          "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "identificacao": { "nome": "Processo fictício", "unidadeAdministradoraCodigo": "CEPS", "tipoProcessoCodigo": "SISU" },
          "opcoesDeCurso": { "numero": 1, "indicaCursoDaListaDeEspera": true }
        }
        """;

    [Fact]
    public async Task ImportarEExportar_IndicacaoLigada_PreservaDeclaracao()
    {
        ClienteDoRascunhoDeTeste cliente = new(fixture);
        await cliente.ConcederAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        Guid original = await cliente.CriarComDocumentoAsync(Conta, Documento);
        JsonObject exportado = await cliente.ExportarAsync(Conta, original);
        Guid copia = await cliente.CriarComDocumentoAsync(Conta, exportado.ToJsonString());
        JsonObject novamente = await cliente.ExportarAsync(Conta, copia);

        exportado["opcoesDeCurso"]!["indicaCursoDaListaDeEspera"]!.GetValue<bool>().Should().BeTrue();
        novamente["opcoesDeCurso"]!["indicaCursoDaListaDeEspera"]!.GetValue<bool>().Should().BeTrue();
    }
}
