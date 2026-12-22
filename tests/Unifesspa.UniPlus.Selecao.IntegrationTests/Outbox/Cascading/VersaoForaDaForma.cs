namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal static class VersaoForaDaForma
{
    internal static async Task<VersaoConfiguracao> SucederAsync(CascadingFixture fixture, Guid processo, Action<JsonObject> alterar)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao anterior = await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processo).OrderByDescending(v => v.NumeroVersao).FirstAsync();
        JsonObject registro = JsonNode.Parse(anterior.ConfiguracaoCongelada)!.AsObject();
        alterar(registro);
        DocumentoCongelado congelado = new(PerfilCanonicoV1.Instancia.Serializar(registro), anterior.SchemaVersion, anterior.AlgoritmoHash, anterior.AtoCriadorHash);
        VersaoConfiguracao sucessora = VersaoConfiguracao.Suceder(anterior, congelado, Guid.CreateVersion7(), "plataforma-admin", DateTimeOffset.UtcNow);
        db.VersoesConfiguracao.Add(sucessora);
        await db.SaveChangesAsync();
        return sucessora;
    }

    internal static Task<VersaoConfiguracao> TornarIlegivelAsync(CascadingFixture fixture, Guid processo) =>
        SucederAsync(fixture, processo, registro => registro["hashesEdital"]!["anexos"] = "sim");
}
