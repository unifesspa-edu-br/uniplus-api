namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class FasesComAssinantesAConferir
{
    internal static IReadOnlyList<FaseCronograma> Selecionar(
        IReadOnlyCollection<FaseCronograma>? fasesDaVersaoPublicada, IReadOnlyCollection<FaseCronograma> fasesAtuais)
    {
        ArgumentNullException.ThrowIfNull(fasesAtuais);
        return [.. fasesAtuais.Where(fase => fase.Assinantes is not null && Mudou(fase, fasesDaVersaoPublicada))];
    }

    private static bool Mudou(FaseCronograma fase, IReadOnlyCollection<FaseCronograma>? anteriores)
    {
        FaseCronograma? anterior = anteriores?.FirstOrDefault(item => item.TipoFaseOrigemId == fase.TipoFaseOrigemId);
        return anterior?.Assinantes is null || !fase.Assinantes!.Codigos.SequenceEqual(anterior.Assinantes.Codigos, StringComparer.Ordinal);
    }
}
