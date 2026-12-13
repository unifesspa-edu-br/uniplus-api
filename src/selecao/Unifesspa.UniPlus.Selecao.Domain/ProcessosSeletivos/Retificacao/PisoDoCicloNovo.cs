namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os resultados preliminares publicados cujo ciclo a retificação precisa refazer, calculados do documento: o
/// preliminar entra quando o lugar dele (a fase ou a etapa que o declara) mudou o que entra no preliminar, quando a
/// fase mudou de momento (ganhou ou perdeu fase anterior, pela marca "no mesmo momento da anterior" ou pela ordem), ou quando
/// mudou uma fase que vem antes dela, na versão publicada ou na nova, porque o que vem antes alimenta o que vem depois.
/// Para a etapa, a fase onde ela acontece também conta. O lugar que sai do cronograma novo não conta aqui,
/// porque a saída do item é recusa do ciclo recursal aberto. O sistema não sabe o que é dado de entrada de cada
/// tipo de ato: este é o piso, e o bloco da retificação pode declarar mais.
/// </summary>
internal static class PisoDoCicloNovo
{
    internal static IEnumerable<IdentidadeDoItemDoEdital> Preliminares(
        IReadOnlyCollection<FaseCronograma> fasesDaBase,
        IReadOnlyCollection<EtapaProcesso> etapasDaBase,
        IReadOnlyCollection<FaseCronograma> fasesNovas,
        IReadOnlyCollection<EtapaProcesso> etapasNovas,
        IReadOnlySet<IdentidadeDoItemDoEdital> preliminaresAbertos)
    {
        HashSet<Guid> fasesAtingidas = FasesAtingidas(fasesDaBase, fasesNovas);
        HashSet<Guid> etapasAtingidas = EtapasAtingidas(fasesDaBase, etapasDaBase, etapasNovas, fasesAtingidas);
        return ProdutosDosItensAtingidos(fasesDaBase, etapasDaBase, fasesAtingidas, etapasAtingidas)
            .Where(preliminaresAbertos.Contains);
    }

    private static IEnumerable<IdentidadeDoItemDoEdital> ProdutosDosItensAtingidos(
        IReadOnlyCollection<FaseCronograma> fases, IReadOnlyCollection<EtapaProcesso> etapas,
        HashSet<Guid> fasesAtingidas, HashSet<Guid> etapasAtingidas) =>
    [
        .. fases.Where(fase => fasesAtingidas.Contains(fase.TipoFaseOrigemId))
            .SelectMany(static fase => fase.Produtos.Select(produto => IdentidadeDoItemDoEdital.DaFase(fase, produto))),
        .. etapas.Where(etapa => etapasAtingidas.Contains(etapa.Id))
            .SelectMany(static etapa => etapa.Produtos.Select(produto => IdentidadeDoItemDoEdital.DaEtapa(etapa, produto))),
    ];

    private static HashSet<Guid> FasesAtingidas(IReadOnlyCollection<FaseCronograma> fasesDaBase, IReadOnlyCollection<FaseCronograma> fasesNovas)
    {
        FaseCronograma[] fasesMantidas = [.. fasesNovas.Where(fase => fasesDaBase.Any(basePublicada => basePublicada.Chave.Valor == fase.Chave.Valor))];
        Dictionary<Guid, FaseCronograma> novasPorOrigem = fasesMantidas.ToDictionary(static fase => fase.TipoFaseOrigemId);
        HashSet<Guid> mantidas = [.. fasesDaBase.Select(static fase => fase.TipoFaseOrigemId).Where(novasPorOrigem.ContainsKey)];
        Dictionary<Guid, HashSet<Guid>> antesNaBase = MantidasAntesDeCada(fasesDaBase, fasesDaBase, mantidas);
        Dictionary<Guid, HashSet<Guid>> antesNasNovas = MantidasAntesDeCada(fasesNovas, fasesDaBase, mantidas);
        HashSet<Guid> alteradas = FasesAlteradas(fasesDaBase, novasPorOrigem, antesNaBase, antesNasNovas);

        return
        [
            .. mantidas.Where(origem => alteradas.Contains(origem)
                || alteradas.Any(alterada => antesNaBase[origem].Contains(alterada) || antesNasNovas[origem].Contains(alterada))),
        ];
    }

    // Alterada é a fase mantida cuja entrada do preliminar, marca ou momento mudou, ainda que nenhum campo dela tenha sido editado.
    private static HashSet<Guid> FasesAlteradas(
        IReadOnlyCollection<FaseCronograma> fasesDaBase,
        Dictionary<Guid, FaseCronograma> novasPorOrigem,
        Dictionary<Guid, HashSet<Guid>> antesNaBase,
        Dictionary<Guid, HashSet<Guid>> antesNasNovas) =>
    [
        .. fasesDaBase
            .Where(fase => novasPorOrigem.TryGetValue(fase.TipoFaseOrigemId, out FaseCronograma? nova)
                && (EntradaOuMarcaMudou(fase, nova) || !antesNaBase[fase.TipoFaseOrigemId].SetEquals(antesNasNovas[fase.TipoFaseOrigemId])))
            .Select(static fase => fase.TipoFaseOrigemId),
    ];

    private static bool EntradaOuMarcaMudou(FaseCronograma daBase, FaseCronograma nova) =>
        !daBase.EntradaDoPreliminar().Equals(nova.EntradaDoPreliminar()) || daBase.NoMesmoMomentoDaAnterior != nova.NoMesmoMomentoDaAnterior;

    // O momento da fase mantida é o conjunto das fases mantidas que vêm antes dela na ordem da versão: o número do momento muda
    // em todas só por entrar uma fase no começo, e o conjunto muda só nas que ganham ou perdem uma anterior.
    private static Dictionary<Guid, HashSet<Guid>> MantidasAntesDeCada(
        IReadOnlyCollection<FaseCronograma> fasesDaVersao, IReadOnlyCollection<FaseCronograma> fasesDaBase, HashSet<Guid> mantidas)
    {
        OrdemDoCronograma ordem = OrdemDoCronograma.Do(fasesDaVersao);
        FaseCronograma[] daVersao = [.. fasesDaVersao.Where(fase => mantidas.Contains(fase.TipoFaseOrigemId)
            && fasesDaBase.Any(basePublicada => basePublicada.Chave.Valor == fase.Chave.Valor))];

        return daVersao.ToDictionary(
            static fase => fase.TipoFaseOrigemId,
            fase => daVersao.Where(outra => ordem.Posterior(fase, outra)).Select(static outra => outra.TipoFaseOrigemId).ToHashSet());
    }

    private static HashSet<Guid> EtapasAtingidas(
        IReadOnlyCollection<FaseCronograma> fasesDaBase,
        IReadOnlyCollection<EtapaProcesso> etapasDaBase,
        IReadOnlyCollection<EtapaProcesso> etapasNovas,
        HashSet<Guid> fasesAtingidas)
    {
        Dictionary<Guid, EtapaProcesso> novasPorId = etapasNovas.ToDictionary(static etapa => etapa.Id);

        return
        [
            .. etapasDaBase
                .Where(etapa => novasPorId.TryGetValue(etapa.Id, out EtapaProcesso? nova)
                    && (!etapa.EntradaDoPreliminar().Equals(nova.EntradaDoPreliminar()) || EstaNaFaseAtingida(etapa, fasesDaBase, fasesAtingidas)))
                .Select(static etapa => etapa.Id),
        ];
    }

    private static bool EstaNaFaseAtingida(EtapaProcesso etapa, IReadOnlyCollection<FaseCronograma> fasesDaBase, HashSet<Guid> fasesAtingidas) =>
        fasesDaBase.FaseDaEtapa(etapa) is { } fase
        && fasesAtingidas.Contains(fase.TipoFaseOrigemId);
}
