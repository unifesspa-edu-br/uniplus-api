namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Grava os dados calculados como quem efetiva um cálculo: numa transação, que só se confirma se todas as revisões avançarem.</summary>
internal static class GravacaoDeDadosCalculadosDeTeste
{
    /// <returns>Se tudo foi confirmado; falso quando uma inscrição mudou desde a leitura, e então nada fica.</returns>
    internal static async Task<bool> GravarAsync(IServiceProvider servicos, IReadOnlyList<DadoCalculadoAGravar> calculados, DateTimeOffset instante)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IGravacaoDosDadosCalculados gravacao = escopo.ServiceProvider.GetRequiredService<IGravacaoDosDadosCalculados>();
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        IReadOnlyDictionary<Guid, int> revisoesLidas = await gravacao.PrepararAsync(calculados, instante);
        await banco.SaveChangesAsync();
        bool avancaram = await gravacao.TentarAvancarRevisoesAsync(revisoesLidas);
        if (avancaram) await transacao.CommitAsync();
        return avancaram;
    }
}
