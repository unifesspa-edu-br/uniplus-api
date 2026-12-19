namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.ClienteDoRascunhoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class BancaDaConsultaDoInepEndpointTests(CascadingFixture fixture) : IAsyncLifetime, IAsyncDisposable
{
    private const string Conta = "conta_ficticia_consulta_inep";
    private const string Codigo = "uniplus.selecao.processo_seletivo.banca_da_consulta_do_inep_ambigua";
    private readonly CenarioDaPublicacaoDoRascunho _cenario = new(fixture, comNotaDoEnem: true);

    public Task InitializeAsync() => _cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();
    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact]
    public async Task Publicar_BancaDaConsultaAmbigua_Responde422()
    {
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, TornarAmbiguaNoRascunho);
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        await ConferirRecusaAsync(resposta);
    }

    [Fact]
    public async Task Retificar_BancaDaConsultaAmbigua_Responde422()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoComNotaDoEnemAsync(fixture, "Processo fictício da consulta");
        using (cliente)
        {
            (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            TornarAmbigua(configuracao);
            using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, configuracao);
            await ConferirRecusaAsync(resposta);
        }
    }

    private static void TornarAmbiguaNoRascunho(JsonObject documento)
    {
        TornarAmbigua(documento);
        JsonNode fase = documento["cronograma"]!["fases"]!.AsArray().Single(f => f!["tipoFaseCodigo"]!.GetValue<string>() == "IMPORTACAO_NOTAS_INEP")!;
        fase["tipoFaseCodigo"] = "AVALIACAO";
    }

    private static void TornarAmbigua(JsonObject documento)
    {
        JsonNode fase = documento["cronograma"]!["fases"]!.AsArray().Single(f => f!["tipoFaseCodigo"]!.GetValue<string>() == "IMPORTACAO_NOTAS_INEP")!;
        documento["etapas"]![0]!["faseChave"] = fase["chave"]!.DeepClone();
        JsonArray bancas = fase["bancasRequeridas"]!.AsArray();
        JsonNode segunda = bancas[0]!.DeepClone();
        segunda["chave"] = "segunda_importacao";
        segunda.AsObject().Remove("id");
        bancas.Add(segunda);

    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        JsonElement[] erros = [.. (await Corpo(resposta)).GetProperty("errors").EnumerateArray()];
        erros.Should().Contain(erro => erro.GetProperty("code").GetString() == Codigo);
    }
}
