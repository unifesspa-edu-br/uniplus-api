namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Um prazo gravado, com o número da versão que o rege.</summary>
internal sealed record PrazoGravado(Guid AtoId, int NumeroDaVersao, DateTimeOffset InicioDaAdmissao, DateTimeOffset InicioDaContagem, DateTimeOffset FimExclusivo);

/// <summary>Lê os prazos de recurso gravados para o processo.</summary>
internal static class PrazosDeRecursoNoBanco
{
    internal static async Task<IReadOnlyList<PrazoGravado>> DoProcessoAsync(IServiceProvider servicos, Guid processoId)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        return await banco.Set<PrazoDeRecurso>().AsNoTracking()
            .Where(prazo => prazo.ProcessoSeletivoId == processoId)
            .Join(banco.Set<VersaoConfiguracao>(), static prazo => prazo.VersaoConfiguracaoId, static versao => versao.Id, static (prazo, versao) =>
                new PrazoGravado(prazo.AtoId, versao.NumeroVersao, prazo.InicioDaAdmissao, prazo.InicioDaContagem, prazo.FimExclusivo))
            .ToListAsync();
    }
}
