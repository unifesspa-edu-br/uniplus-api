namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>
/// Tudo o que uma retificação grava ou muda no processo: as versões (pelo resumo de cada uma), os atos, a versão que a divulgação
/// mostra e o fim das fases e das etapas. A fila de envio fica de fora: o processamento assíncrono de uma publicação anterior a esvazia
/// durante o teste, e a recusa não grava nela. A recusa não pode alterar nenhum desses registros.
/// </summary>
internal sealed record EstadoGravadoDoProcesso(
    IReadOnlyList<string> ResumosDasVersoes,
    int Atos,
    int VersaoDivulgada,
    IReadOnlyList<DateTimeOffset?> FinsDosPeriodos)
{
    internal static async Task<EstadoGravadoDoProcesso> LerAsync(CascadingApiFactory api, Guid processoId)
    {
        ArgumentNullException.ThrowIfNull(api);
        IServiceProvider servicos = api.Services;
        List<VersaoConfiguracao> versoes = await EstadoDaRetificacaoNoBanco.VersoesAsync(servicos, processoId);

        return new(
            [.. versoes.Select(static versao => versao.HashConfiguracao)],
            await EstadoDaRetificacaoNoBanco.AtosDoProcessoAsync(servicos, processoId),
            (await EstadoDaRetificacaoNoBanco.DivulgacaoAsync(servicos, processoId)).NumeroVersao,
            await FinsAsync(servicos, processoId));
    }

    /// <summary>O tipo e o item de cada ato do processo, na ordem em que foram registrados.</summary>
    internal static async Task<IReadOnlyList<(string Tipo, string? Item)>> AtosEmOrdemDeRegistroAsync(IServiceProvider servicos, Guid processoId)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        List<AtoDoProcesso> atos = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AtosDoProcesso
            .AsNoTracking().Where(ato => ato.ProcessoSeletivoId == processoId).OrderBy(ato => ato.OrdemDeRegistro).ToListAsync();

        return [.. atos.Select(static ato => (ato.TipoCodigo, ato.ItemDoEdital))];
    }

    private static async Task<IReadOnlyList<DateTimeOffset?>> FinsAsync(IServiceProvider servicos, Guid processoId)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        ProcessoSeletivo processo = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos
            .AsNoTracking().Include(p => p.CronogramaFases).Include(p => p.Etapas).SingleAsync(p => p.Id == processoId);

        return
        [
            .. processo.CronogramaFases.OrderBy(static fase => fase.Ordem).Select(static fase => fase.Fim),
            .. processo.Etapas.OrderBy(static etapa => etapa.Ordem).Select(static etapa => etapa.Fim),
        ];
    }
}
