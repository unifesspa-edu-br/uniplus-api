namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Encontra itens da versão publicada pela chave.</summary>
internal static class ItensDaVersaoPublicada
{
    internal static FaseCronograma? FaseDeMesmaChave(this IEnumerable<FaseCronograma> fases, FaseCronograma fase) =>
        fases.FirstOrDefault(publicada => MesmaChave(publicada.Chave, fase.Chave));

    internal static EtapaProcesso? EtapaDeMesmaChave(this IEnumerable<EtapaProcesso> etapas, EtapaProcesso etapa) =>
        etapas.FirstOrDefault(publicada => MesmaChave(publicada.Chave, etapa.Chave));

    internal static bool TemFaseDeMesmaChave(this IEnumerable<FaseCronograma> fases, FaseCronograma fase) =>
        fases.FaseDeMesmaChave(fase) is not null;

    internal static bool TemEtapaDeMesmaChave(this IEnumerable<EtapaProcesso> etapas, EtapaProcesso etapa) =>
        etapas.EtapaDeMesmaChave(etapa) is not null;

    internal static bool BancaJaExistiaNaVersaoPublicada(this IEnumerable<ChaveLocal> chaves, ChaveLocal chave) =>
        chaves.Any(publicada => MesmaChave(publicada, chave));

    private static bool MesmaChave(ChaveLocal publicada, ChaveLocal nova) => string.Equals(publicada.Valor, nova.Valor, StringComparison.Ordinal);
}
