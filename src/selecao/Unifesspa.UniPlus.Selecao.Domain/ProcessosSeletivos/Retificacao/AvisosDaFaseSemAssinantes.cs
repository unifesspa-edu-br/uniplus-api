namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O aviso de cada fase que tinha assinantes na versão publicada, fica sem nenhum no arquivo da retificação e ainda
/// não tem item publicado. O aviso não impede o envio; ele explica o efeito de omitir a lista.
/// </summary>
internal static class AvisosDaFaseSemAssinantes
{
    internal static IReadOnlyList<AvisoConformidade> Das(IReadOnlyList<AssinantesAntesEDepois> fases, AndamentoDasFases andamento)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(andamento);
        return [.. fases.Where(fase => DevemAvisar(fase, andamento)).Select(AvisoDa)];
    }

    private static bool DevemAvisar(AssinantesAntesEDepois fase, AndamentoDasFases andamento) =>
        fase.Antes.Count > 0 && fase.Agora.Count == 0
        && !ConferenciaDosAssinantesDeItemExecutado.FaseTemItemPublicado(fase.ChaveDaFase, andamento);

    private static AvisoConformidade AvisoDa(AssinantesAntesEDepois fase) =>
        new(CodigosDeAvisoDeConformidade.FaseFicaSemAssinantes, DimensaoConformidade.Cronograma,
            $"A fase '{fase.NomeDaFase}' fica sem assinantes: a versão publicada tem {fase.Antes.Count}. Sem assinantes, os documentos da fase e das etapas dela não podem ser emitidos. Para manter a lista, envie-a de novo no arquivo.");
}
