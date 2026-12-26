namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>
/// A leitura das chamadas do Ingresso no host de teste: devolve as que encaminharam convocações às bancas, com o envio dos documentos
/// terminado na véspera. O teste grava os encaminhamentos sem passar pela publicação da chamada.
/// </summary>
internal sealed class EnvioTerminadoNaVespera(Func<UniPlusDbContext> criarContexto) : IChamadasPublicadasReader
{
    public async Task<IReadOnlyList<ChamadaPublicadaView>> DoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        DateTimeOffset fim = DateTimeOffset.UtcNow.AddDays(-1);
        await using UniPlusDbContext contexto = criarContexto();
        var encaminhadas = await contexto.EncaminhamentosDaConvocacao.AsNoTracking()
            .Where(encaminhamento => encaminhamento.ProcessoSeletivoId == processoSeletivoId)
            .Select(encaminhamento => new { encaminhamento.ChamadaId, encaminhamento.VersaoConfiguracaoId })
            .Distinct().ToListAsync(cancellationToken);
        if (encaminhadas.Count == 0)
        {
            return [];
        }

        string fase = await ChaveDaFaseAsync(contexto, processoSeletivoId, cancellationToken);
        return [.. encaminhadas.Select(encaminhada => new ChamadaPublicadaView(encaminhada.ChamadaId,
            EncaminhamentosDeTeste.NumeroDaChamadaDeTeste.Valor, fase, encaminhada.VersaoConfiguracaoId, fim.AddDays(-5), fim.AddDays(-5), fim, Excluida: false))];
    }

    /// <summary>A chave da única fase do processo do cenário, que a versão publicada repete.</summary>
    internal static async Task<string> ChaveDaFaseAsync(UniPlusDbContext contexto, Guid processoId, CancellationToken cancellationToken) =>
        (await contexto.Set<FaseCronograma>().AsNoTracking().SingleAsync(fase => fase.ProcessoSeletivoId == processoId, cancellationToken)).Chave.Valor;
}
