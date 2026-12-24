namespace Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O lugar da banca (fase e etapa) nas tabelas da configuração em edição, que é a que a composição da banca monta. A banca que a unidade
/// cadastrou não tem declaração própria: está no lugar em que a origem dela é declarada. Quando os vínculos apontam uma versão
/// publicada, o lugar vale nessa versão e se confere em memória, pela <see cref="LugarDaBancaNaVersao"/>.
/// </summary>
internal static class BancasNoLugar
{
    public static IQueryable<Guid> Consultar(UniPlusDbContext contexto, Guid processoId, VinculosDaBanca banca) =>
        Consultar(contexto, processoId, (banca.FaseId, banca.EtapaId), [banca.BancaId]);

    /// <summary>Das bancas informadas, as que estão no lugar.</summary>
    public static IQueryable<Guid> Consultar(
        UniPlusDbContext contexto, Guid processoId, (Guid FaseId, Guid? EtapaId) lugar, IReadOnlyCollection<Guid> bancas)
    {
        IQueryable<Guid> declaradas = lugar.EtapaId is { } etapaId
            ? DeclaradasNaEtapa(contexto, processoId, lugar.FaseId, etapaId)
            : contexto.Set<BancaRequerida>().Where(declaracao => declaracao.FaseCronogramaId == lugar.FaseId).Select(static declaracao => declaracao.Id);
        return contexto.Set<IdentidadeDaBanca>()
            .Where(banca => banca.ProcessoSeletivoId == processoId && bancas.Contains(banca.Id)
                && declaradas.Contains(banca.BancaDeOrigemId ?? banca.Id))
            .Select(static banca => banca.Id);
    }

    private static IQueryable<Guid> DeclaradasNaEtapa(UniPlusDbContext contexto, Guid processoId, Guid faseId, Guid etapaId) =>
        from declaracao in contexto.Set<BancaDaEtapa>()
        join etapa in contexto.Set<EtapaProcesso>() on declaracao.EtapaProcessoId equals etapa.Id
        join fase in contexto.Set<FaseCronograma>() on etapa.FaseCodigo equals fase.Codigo
        where etapa.Id == etapaId && fase.Id == faseId && etapa.ProcessoSeletivoId == processoId && fase.ProcessoSeletivoId == processoId
        select declaracao.Id;
}
