namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class PutDaCorrecaoEndpointTests(CascadingFixture fixture)
{
    private const string Campo = "CAMPO_DO_COMPLEMENTO";
    private const string Alteracao = "alteracao pendente";
    private const string Original = "resposta enviada";

    [Fact]
    public async Task Put_EnviadaComDoisFormularios_PreservaEnvioECifraCorrecaoERecusaOutraAba()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComFormulariosObrigatorios(nameof(Put_EnviadaComDoisFormularios_PreservaEnvioECifraCorrecaoERecusaOutraAba),
            ("COMPLEMENTO_DA_INSCRICAO", Campo));
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        await EnviarAsync(cliente, processo, inicio);
        await CorrigirEConferirAsync(cliente, processo);
        await ConferirBancoAsync(processo.Id, inicio.GetProperty("id").GetGuid());
    }

    private static async Task CorrigirEConferirAsync(HttpClient cliente, ProcessoSeletivo processo)
    {
        JsonElement enviada = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        using HttpResponseMessage primeira = await CorrigirAsync(cliente, processo, enviada);
        using HttpResponseMessage segunda = await CorrigirAsync(cliente, processo, enviada);
        primeira.StatusCode.Should().Be(HttpStatusCode.OK, await primeira.Content.ReadAsStringAsync());
        segunda.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        JsonElement resposta = await primeira.Content.ReadFromJsonAsync<JsonElement>();
        resposta.GetProperty("formulario").GetProperty("respostas").GetProperty(Campo).GetString().Should().Be(Alteracao);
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

    private static async Task EnviarAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement inicio)
    {
        Dictionary<string, JsonElement> respostas = new() { [Campo] = JsonSerializer.SerializeToElement(Original) };
        object corpo = CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, respostas);
        using HttpResponseMessage envio = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao/envio", "recibo-da-inscricao", corpo, inicio.GetProperty("eTag").GetString(), null);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> CorrigirAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement enviada) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Put, $"/api/selecao/processos-seletivos/{processo.Id}/inscricao",
            "inscricao", CenarioDeInscricaoPublicada.PedidoDeEnvio(processo,
                new Dictionary<string, JsonElement> { [Campo] = JsonSerializer.SerializeToElement(Alteracao) }),
            enviada.GetProperty("eTag").GetString(), null);

    private async Task ConferirBancoAsync(Guid processo, Guid inscricaoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IInscricaoRepository inscricoes = escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>();
        Inscricao inscricao = (await inscricoes.ObterAtivaPorProcessoECpfAsync(processo, PersonasDeTeste.FernandaDrumond))!;
        inscricao.Formulario.Preenchimento.Respostas[Campo].GetString().Should().Be(Original);
        List<CorrecaoPendenteRecord> correcoes = await db.Set<CorrecaoPendenteRecord>().AsNoTracking().Where(c => c.InscricaoId == inscricaoId).ToListAsync();
        correcoes.Should().ContainSingle();
        Encoding.UTF8.GetString(correcoes[0].ConteudoCifrado).Should().NotContain(Alteracao);
    }
}
