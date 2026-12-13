namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusasDosAnexosEDoPeriodoNoEditalEndpointTests;

internal static class PeriodoDaAnaliseDeTeste
{
    internal static async Task<(HttpClient Client, Guid Id, Guid Edital)> PublicadoSemColetaAsync(CascadingFixture fixture, string nome)
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        HttpClient client = api.CreateClient();
        (Guid id, Guid edital) = await SemearProcessoSemFaseDeColetaAsync(api, nome);
        using HttpResponseMessage resposta = await PostPublicarAsync(client, id, edital, MakeIdempotencyKey(), comPeriodoDeInscricao: true);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        return (client, id, edital);
    }

    internal static async Task<Guid> SemearRegraAsync(CascadingApiFactory api)
    {
        await TiposDeEtapaSeeder.SemearAsync(api.Services, ObrigatoriedadeLegalNaoAtendidaSeeder.TipoEtapaNaoOfertada);
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await ObrigatoriedadeLegalNaoAtendidaSeeder.SemearAsync(db, $"TEST_GATE_{Guid.CreateVersion7():N}".ToUpperInvariant());
    }

    internal static async Task DesativarRegraAsync(CascadingApiFactory api, Guid regra)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        await PublicarProcessoSeletivoRecusasEndpointTests.DesativarRegraAsync(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), regra);
    }
}
