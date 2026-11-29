namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCronogramaDeFasesPeloEndpoint;

[Collection(CascadingCollection.Name)]
public sealed class PedidoDeReenvioPublicadoEndpointTests(CascadingFixture fixture)
{
    private const string Codigo = "HABILITACAO";
    private static readonly FakeTimeProvider Relogio = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Publicar_TipoDeFaseAlterado_MantemPedidoDeReenvioNaVersao()
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        FaseCanonica fase = (await ProcurarFaseCanonicaAsync(fixture.Factory, Codigo))!;
        bool original = fase.Sinalizadores.PermitePedidoDeReenvio;
        try
        {
            await DefinirMarcaAsync(fase.Id, true);
            await PublicarEConferirAsync(fase.Id);
        }
        finally
        {
            await DefinirMarcaAsync(fase.Id, original);
        }
    }

    private async Task PublicarEConferirAsync(Guid faseId)
    {
        FaseCanonica fase = (await ProcurarFaseCanonicaAsync(fixture.Factory, Codigo))!;
        fase.Sinalizadores.PermitePedidoDeReenvio.Should().BeTrue();
        (Guid processoId, Guid documentoId) = await SemearAsync(fase);
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(Relogio))));
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage resposta = await PublicarAsync(cliente, processoId, documentoId);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await DefinirMarcaAsync(faseId, false);
        (await ProcurarFaseCanonicaAsync(fixture.Factory, Codigo))!.Sinalizadores.PermitePedidoDeReenvio.Should().BeFalse();
        JsonNode publicada = await LerFasePublicadaAsync(cliente, processoId);
        publicada["tipoFaseOrigemId"]!.GetValue<Guid>().Should().Be(faseId);
        publicada["permitePedidoDeReenvio"]!.GetValue<bool>().Should().BeTrue();
    }

    private async Task<(Guid ProcessoId, Guid DocumentoId)> SemearAsync(FaseCanonica fase)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, Opcoes(fase), Relogio);
        return (processo.Id, documento.Id);
    }

    private static OpcoesDoProcessoSeletivoPublicavel Opcoes(FaseCanonica fase)
    {
        OrigemCanonicaDaFase origem = FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital(Codigo) with
        {
            OrigemId = fase.Id,
            PermitePedidoDeReenvio = fase.Sinalizadores.PermitePedidoDeReenvio,
        };
        return new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Pedido de reenvio {Guid.CreateVersion7()}",
            FasesAdicionais = [FaseDoCronogramaPublicavelDeTeste.Criar(origem, 2, new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 2, 10, 0, 0, 0, TimeSpan.Zero))],
        };
    }

    private async Task DefinirMarcaAsync(Guid faseId, bool marca)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await db.Database.ExecuteSqlAsync($"UPDATE configuracao.tipos_de_fase SET permite_pedido_de_reenvio = {marca} WHERE id = {faseId}");
    }

    private static async Task<HttpResponseMessage> PublicarAsync(HttpClient cliente, Guid processoId, Guid documentoId)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processoId}/publicacao", UriKind.Relative));
        pedido.Content = JsonContent.Create(new { numero = "001/2026", documentoEditalId = documentoId, ato = new { orgao = "CEPS", serie = "EDITAL", ano = 2026, dataDoAto = "2026-01-01", assinante = "Direção", tipoAtoCodigo = "EDITAL_ABERTURA" } });
        Autenticar(pedido);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await cliente.SendAsync(pedido);
    }

    private static async Task<JsonNode> LerFasePublicadaAsync(HttpClient cliente, Guid processoId)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{processoId}/snapshot-vigente?instante=9990-01-01T00%3A00%3A00Z", UriKind.Relative));
        Autenticar(pedido);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonNode documento = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!;
        return documento["configuracao"]!["cronogramaFases"]!["fases"]!.AsArray()
            .Single(fase => fase!["codigo"]!.GetValue<string>() == Codigo)!;
    }
}
