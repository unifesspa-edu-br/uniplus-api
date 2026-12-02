namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class InscricaoCanceladaOperacoesEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Operacoes_InscricaoCancelada_RespondemComCodigoDeCancelamento()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComFormulariosObrigatorios(nameof(Operacoes_InscricaoCancelada_RespondemComCodigoDeCancelamento));
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        using HttpResponseMessage envio = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao/envio", "recibo-da-inscricao",
            CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, new Dictionary<string, JsonElement>()), inicio.GetProperty("eTag").GetString(), null);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        JsonElement enviada = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        await CancelarAsync(cliente, processo.Id, enviada);
        await ConferirOperacoesAsync(cliente, processo.Id, enviada.GetProperty("eTag").GetString());
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost() => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(CenarioDeInscricaoPublicada.DentroDoPeriodo));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(CenarioDeInscricaoPublicada.GeoQueConfirma()));
        }));

    private async Task PublicarAsync(ProcessoSeletivo processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo, relogio: CenarioDeInscricaoPublicada.DentroDoPeriodo);
    }

    private static async Task CancelarAsync(HttpClient cliente, Guid processo, JsonElement enviada)
    {
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo}/inscricao/cancelamento", "inscricao", null, enviada.GetProperty("eTag").GetString(), null);
        resposta.IsSuccessStatusCode.Should().BeTrue(await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirOperacoesAsync(HttpClient cliente, Guid processo, string? etag)
    {
        string rota = $"/api/selecao/processos-seletivos/{processo}/inscricao";
        Guid arquivo = Guid.NewGuid();
        await ConferirAsync(cliente, HttpMethod.Post, $"{rota}/documentos/envios", new { exigenciaId = Guid.NewGuid(), tipoDeMidia = "application/pdf", tamanhoBytes = 1024 }, null);
        await ConferirAsync(cliente, HttpMethod.Post, $"{rota}/documentos/envios/{arquivo}/confirmacao", new { etag = "etag" }, null);
        await ConferirAsync(cliente, HttpMethod.Delete, $"{rota}/documentos/arquivos/{arquivo}", null, null);
        await ConferirAsync(cliente, HttpMethod.Delete, $"{rota}/correcao-pendente", null, null);
        await ConferirAsync(cliente, HttpMethod.Put, rota, new { }, etag);
    }

    private static async Task ConferirAsync(HttpClient cliente, HttpMethod metodo, string rota, object? corpo, string? etag)
    {
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, metodo, rota, "inscricao", corpo, etag, null);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, conteudo);
        conteudo.Should().Contain("uniplus.selecao.inscricao.inscricao_cancelada");
    }
}
