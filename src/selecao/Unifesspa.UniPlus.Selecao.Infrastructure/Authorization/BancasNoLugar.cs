namespace Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O lugar da banca (fase e etapa) nas tabelas da configuração em edição, que é a que a composição da banca monta. Quando os
/// vínculos apontam uma versão publicada, o lugar vale nessa versão e se confere em memória, pela <see cref="LugarDaBancaNaVersao"/>.
/// </summary>
internal static class BancasNoLugar
{
    public static IQueryable<Guid> Consultar(UniPlusDbContext contexto, Guid processoId, VinculosDaBanca banca) => banca.EtapaId is { } etapaId
        ? from declaracao in contexto.Set<BancaDaEtapa>()
          join etapa in contexto.Set<EtapaProcesso>() on declaracao.EtapaProcessoId equals etapa.Id
          join fase in contexto.Set<FaseCronograma>() on etapa.FaseCodigo equals fase.Codigo
          where declaracao.Id == banca.BancaId && etapa.Id == etapaId && fase.Id == banca.FaseId &&
              etapa.ProcessoSeletivoId == processoId && fase.ProcessoSeletivoId == processoId
          select declaracao.Id
        : contexto.Set<BancaRequerida>().Where(declaracao => declaracao.Id == banca.BancaId &&
            declaracao.FaseCronogramaId == banca.FaseId).Select(declaracao => declaracao.Id);
}
