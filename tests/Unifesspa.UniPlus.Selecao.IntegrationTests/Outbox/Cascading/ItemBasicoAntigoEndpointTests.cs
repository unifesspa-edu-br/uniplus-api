namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoFormularioPeloEndpoint;

[Collection(CascadingCollection.Name)]
public sealed class ItemBasicoAntigoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Rascunho_ItemAntigoLidoEReenviado_GravaItemAtual()
    {
        Contexto contexto = await SemearRascunhoAsync(fixture, "Item antigo");
        (await contexto.PutFormularioAsync("Formulário de inscrição")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await contexto.PutDadosAsync([])).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await AlterarAjudaGravadaAsync(contexto);
        JsonNode processo = await ApoioDoCronogramaDeFasesPeloEndpoint.LerProcessoComoJsonAsync(contexto.Client, contexto.ProcessoId);
        JsonNode formulario = processo["formularios"]!.AsArray().Single(static f => f!["codigo"]!.GetValue<string>() == "INSCRICAO")!;
        JsonArray itens = formulario["coleta"]!["itens"]!.AsArray();
        itens.Single(static i => i!["dadoCodigo"]!.GetValue<string>() == "NOME_SOCIAL")!["apresentacao"]!["ajuda"]!.GetValue<string>().Should().Be("Ajuda antiga");
        (await contexto.PutDadosAsync([.. itens.Select(static item => ParaEscrita(item)!)])).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await AjudaGravadaAsync(contexto)).Should().Be(ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "NOME_SOCIAL").Apresentacao!.Ajuda);
    }

    [Fact]
    public async Task Rascunho_ItemAtualComAntigoGravado_GravaAtual()
    {
        Contexto contexto = await PrepararItemAntigoAsync("Item atual");
        JsonArray itens = await LerItensAsync(contexto);
        ItemNomeSocial(itens)["apresentacao"]!["ajuda"] = AjudaAtual();

        (await contexto.PutDadosAsync([.. itens.Select(static item => ParaEscrita(item)!)])).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await AjudaGravadaAsync(contexto)).Should().Be(AjudaAtual());
    }

    [Fact]
    public async Task Rascunho_ItemDiferenteDoAtualEDoGravado_RecusaSemAlterar()
    {
        Contexto contexto = await PrepararItemAntigoAsync("Item diferente");
        JsonArray itens = await LerItensAsync(contexto);
        int indice = itens.IndexOf(ItemNomeSocial(itens));
        ItemNomeSocial(itens)["apresentacao"]!["ajuda"] = "Outra ajuda";

        using HttpResponseMessage resposta = await contexto.PutDadosAsync([.. itens.Select(static item => ParaEscrita(item)!)]);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonNode erro = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!["errors"]!.AsArray()
            .Single(static e => e!["code"]!.GetValue<string>() == "uniplus.estrutura_formulario.dado_basico_alterado")!;
        erro["field"]!.GetValue<string>().Should().Be($"itens[{indice}]");
        (await AjudaGravadaAsync(contexto)).Should().Be("Ajuda antiga");
    }

    private async Task<Contexto> PrepararItemAntigoAsync(string nome)
    {
        Contexto contexto = await SemearRascunhoAsync(fixture, nome);
        (await contexto.PutFormularioAsync("Formulário de inscrição")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await contexto.PutDadosAsync([])).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await AlterarAjudaGravadaAsync(contexto);
        return contexto;
    }

    private static async Task<JsonArray> LerItensAsync(Contexto contexto)
    {
        JsonNode processo = await ApoioDoCronogramaDeFasesPeloEndpoint.LerProcessoComoJsonAsync(contexto.Client, contexto.ProcessoId);
        JsonNode formulario = processo["formularios"]!.AsArray().Single(static f => f!["codigo"]!.GetValue<string>() == "INSCRICAO")!;
        return formulario["coleta"]!["itens"]!.AsArray();
    }

    private static JsonNode ItemNomeSocial(JsonArray itens) =>
        itens.Single(static i => i!["dadoCodigo"]!.GetValue<string>() == "NOME_SOCIAL")!;

    private static string? AjudaAtual() =>
        ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "NOME_SOCIAL").Apresentacao!.Ajuda;

    private static async Task AlterarAjudaGravadaAsync(Contexto contexto)
    {
        await using AsyncServiceScope scope = contexto.Api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        int alterados = await db.Set<DadoColetado>().Where(d => d.ProcessoSeletivoId == contexto.ProcessoId && d.DadoCodigo == "NOME_SOCIAL")
            .ExecuteUpdateAsync(atualizar => atualizar.SetProperty(d => d.Ajuda, "Ajuda antiga"));
        alterados.Should().Be(1);
    }

    private static async Task<string?> AjudaGravadaAsync(Contexto contexto)
    {
        await using AsyncServiceScope scope = contexto.Api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Set<DadoColetado>().Where(d => d.ProcessoSeletivoId == contexto.ProcessoId && d.DadoCodigo == "NOME_SOCIAL")
            .Select(static d => d.Ajuda).SingleAsync();
    }

    private static JsonNode? ParaEscrita(JsonNode? node)
    {
        if (node is JsonObject objeto)
        {
            if (objeto.Count == 2 && objeto.ContainsKey("rotulo") && objeto.TryGetPropertyValue("codigo", out JsonNode? codigo))
            {
                return codigo?.DeepClone();
            }

            return new JsonObject(objeto.Select(static p => KeyValuePair.Create(p.Key, ParaEscrita(p.Value))));
        }

        return node is JsonArray array ? new JsonArray([.. array.Select(ParaEscrita)]) : node?.DeepClone();
    }
}
