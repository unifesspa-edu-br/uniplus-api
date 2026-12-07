namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

internal static class ApoioDaRemocaoDeDocumento
{
    public static WebApplicationFactory<HostAssemblyMarker> ComEsperaLonga(WebApplicationFactory<HostAssemblyMarker> host) =>
        host.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["TravaDoProcesso:EsperaMaxima"] = "00:00:30" })));

    public static string Rota(Guid processo, Guid documento) =>
        $"/api/selecao/processos-seletivos/{processo}/documentos-a-publicar/{documento}";

    public static Task<HttpResponseMessage> RemoverAsync(ClienteDoRascunhoDeTeste cliente, string pessoa, Guid processo, Guid documento) =>
        cliente.EnviarAsync(pessoa, HttpMethod.Delete, Rota(processo, documento));

    public static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid processo, Guid documento)
    {
        using HttpRequestMessage pedido = PublicarAtoAvulsoEndpointTests.Autenticado(HttpMethod.Delete, Rota(processo, documento));
        return await cliente.SendAsync(pedido);
    }

    public static async Task<(HttpResponseMessage, HttpResponseMessage)> DisputarAsync(
        SessaoQueRetemProcessoOuRascunho retida, CascadingFixture fixture, bool remocaoPrimeiro,
        Func<Task<HttpResponseMessage>> remover, Func<Task<HttpResponseMessage>> publicar)
    {
        List<Task<HttpResponseMessage>> tarefas = [];
        try
        {
            await EnfileirarAsync(retida, tarefas, remocaoPrimeiro ? remover : publicar);
            await EnfileirarAsync(retida, tarefas, remocaoPrimeiro ? publicar : remover);
            await retida.LiberarAsync();
            HttpResponseMessage[] respostas = await Task.WhenAll(tarefas).WaitAsync(TimeSpan.FromSeconds(60));
            return remocaoPrimeiro ? (respostas[0], respostas[1]) : (respostas[1], respostas[0]);
        }
        finally { await retida.LiberarAsync(); await AguardarPendentesAsync(tarefas, fixture); }
    }

    private static async Task EnfileirarAsync(SessaoQueRetemProcessoOuRascunho retida,
        List<Task<HttpResponseMessage>> tarefas, Func<Task<HttpResponseMessage>> envio)
    {
        tarefas.Add(Task.Run(envio));
        await retida.AguardarOperacoesEsperandoAsync(tarefas.Count);
    }

    private static async Task AguardarPendentesAsync(List<Task<HttpResponseMessage>> tarefas, CascadingFixture fixture)
    {
        try { await Task.WhenAll(tarefas).WaitAsync(TimeSpan.FromSeconds(60)); }
        catch (TimeoutException) { fixture.MarcarComoInutilizavel(); throw; }
    }
}
