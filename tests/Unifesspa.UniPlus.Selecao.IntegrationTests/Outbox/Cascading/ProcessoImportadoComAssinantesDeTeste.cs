namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

/// <summary>
/// A importação de um documento de configuração com assinantes: a configuração exportada de um processo publicado recebe nome e
/// identificador legível novos e os assinantes das fases, vira rascunho e é cadastrada como processo.
/// </summary>
internal static class ProcessoImportadoComAssinantesDeTeste
{
    private const string ContaDeQuemImporta = "conta-ficticia-de-quem-importa";

    internal static async Task<Guid> ImportarAsync(
        CascadingFixture fixture, ClienteDoRascunhoDeTeste cliente, Guid unidade, Guid processoDeOrigem, params string[][] assinantesPorFase)
    {
        await using CenarioDaPublicacaoDoRascunho acesso = new(fixture, cliente);
        await acesso.ConcederConfigurarEPublicarAsync(ContaDeQuemImporta, unidade);
        JsonObject documento = await acesso.ExportarParaNovoProcessoAsync(ContaDeQuemImporta, processoDeOrigem, $"Processo importado {Guid.CreateVersion7()}");
        DeclararOsAssinantes(documento, assinantesPorFase);
        Guid rascunho = await cliente.CriarComDocumentoAsync(ContaDeQuemImporta, documento.ToJsonString());
        using HttpResponseMessage cadastro = await cliente.EnviarAsync(
            ContaDeQuemImporta, HttpMethod.Post, $"{ClienteDoRascunhoDeTeste.Rota}/{rascunho}/cadastro", ifMatch: "\"1\"", chave: Guid.CreateVersion7().ToString());
        cadastro.StatusCode.Should().Be(HttpStatusCode.Created, await cadastro.Content.ReadAsStringAsync());

        return rascunho;
    }

    private static void DeclararOsAssinantes(JsonObject documento, string[][] assinantesPorFase)
    {
        JsonArray fases = documento["cronograma"]!["fases"]!.AsArray();
        for (int indice = 0; indice < assinantesPorFase.Length; indice++)
        {
            fases[indice]!["assinantes"] = new JsonArray([.. assinantesPorFase[indice].Select(static codigo => (JsonNode?)codigo)]);
        }
    }
}
