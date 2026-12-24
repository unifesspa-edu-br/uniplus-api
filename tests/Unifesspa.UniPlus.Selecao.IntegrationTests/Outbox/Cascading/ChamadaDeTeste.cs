namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;

internal static class ChamadaDeTeste
{
    /// <summary>Publica no processo uma chamada sem convocados, que fixa a versão informada.</summary>
    internal static async Task<Guid> PublicarAsync(UniPlusDbContext banco, Guid processoId, Guid versaoId)
    {
        Chamada chamada = NovaChamada(processoId, versaoId, ProcessoComResultadosPreliminares.ChaveDaFase, numero: 1);
        await GravarChamadaAsync(banco, chamada, static () => Grupo(Guid.CreateVersion7(), "AC"), []);
        return chamada.Id;
    }
}
