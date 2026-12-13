namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal static class EstadoDaAnaliseDeTeste
{
    internal static async Task<(int Versoes, int Atos, string Situacao)> LerAsync(CascadingFixture fixture, Guid id)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        int versoes = await db.VersoesConfiguracao.AsNoTracking().CountAsync(v => v.ProcessoSeletivoId == id);
        int atos = await db.AtosDoProcesso.AsNoTracking().CountAsync(a => a.ProcessoSeletivoId == id);
        string situacao = (await db.ProcessosSeletivos.AsNoTracking().SingleAsync(p => p.Id == id)).Situacao.ToString();
        return (versoes, atos, situacao);
    }
}
