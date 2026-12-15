namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

internal static class SituacaoParaAnaliseDeTeste
{
    internal static async Task<HttpRequestMessage> PedidoValidoAsync(CascadingFixture fixture, HttpClient client, Guid id, string situacao)
    {
        if (situacao != "RASCUNHO") return await PedidoDeAnaliseDeTeste.PedidoAsync(client, id);
        (HttpClient origem, Guid publicado, _) = await RetificacaoDeProcessoPublicadoDeTeste.PublicadoAsync(fixture, nameof(PedidoValidoAsync));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(origem, publicado);
        return PedidoDeAnaliseDeTeste.Pedido(id, documento, etag);
    }

    internal static async Task<(HttpClient Client, Guid Id)> PrepararAsync(CascadingFixture fixture, string situacao)
    {
        if (situacao == "RASCUNHO")
        {
            (Guid id, _) = await PublicacaoPeloEndpointDeTeste.SemearProcessoAsync(fixture.Factory, nameof(SituacaoParaAnaliseDeTeste));
            return (fixture.Factory.CreateClient(), id);
        }

        (HttpClient client, Guid processo, _) = await RetificacaoDeProcessoPublicadoDeTeste.PublicadoAsync(fixture, nameof(SituacaoParaAnaliseDeTeste));
        await RetificacaoDeProcessoPublicadoDeTeste.AguardarAPublicacaoAssentadaAsync(fixture, processo);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await db.Database.ExecuteSqlAsync($"UPDATE selecao.processos_seletivos SET situacao = {situacao} WHERE id = {processo}");
        return (client, processo);
    }
}
