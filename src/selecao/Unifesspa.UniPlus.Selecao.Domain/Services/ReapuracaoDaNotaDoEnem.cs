namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public enum SituacaoDaReapuracaoDoEnem
{
    SemMudanca,
    Apurada,
    TodasAsLinhasEliminadasNoCurso,
}

/// <summary>Resultado da reapuração de uma inscrição, edição e oferta.</summary>
public sealed class ResultadoDaReapuracaoDoEnem
{
    internal ResultadoDaReapuracaoDoEnem(SituacaoDaReapuracaoDoEnem situacao, MediaPonderada? media, IReadOnlyList<AreaDaAvaliacao> areas)
    {
        Situacao = situacao;
        Media = media;
        Areas = areas;
    }

    public SituacaoDaReapuracaoDoEnem Situacao { get; }
    public MediaPonderada? Media { get; }
    public IReadOnlyList<AreaDaAvaliacao> Areas { get; }
    public override string ToString() => nameof(ResultadoDaReapuracaoDoEnem);
}

/// <summary>Reaplica notas deferidas à avaliação de uma oferta, sem alterar a avaliação recebida.</summary>
public static class ReapuracaoDaNotaDoEnem
{
    public static ResultadoDaReapuracaoDoEnem Apurar(
        AvaliacaoVigente? preliminar, AvaliacaoVigente? vigente, IReadOnlyList<AreaDaAvaliacao> deferidas,
        IReadOnlyList<PesoDaArea> pesos, bool todasAsLinhasEliminadasNoCurso)
    {
        ArgumentNullException.ThrowIfNull(deferidas);
        ArgumentNullException.ThrowIfNull(pesos);
        if (todasAsLinhasEliminadasNoCurso)
            return new(SituacaoDaReapuracaoDoEnem.TodasAsLinhasEliminadasNoCurso, null, []);
        ConferirEntradas(preliminar, vigente, deferidas);
        AreaDaAvaliacao[] areas = SelecionarAreas(preliminar, vigente, deferidas);
        if (areas.Length != AreaDoEnem.Todas.Count || (vigente is not null && areas.All(a => vigente.Areas.Contains(a))))
            return new(SituacaoDaReapuracaoDoEnem.SemMudanca, null, []);
        MediaPonderada media = ApuracaoDaNotaDoEnem.Apurar(
            [.. areas.Select(static a => new ResultadoDaAreaNoRetorno(a.AreaCodigo, a.Nota, a.Situacao))], pesos);
        return new(SituacaoDaReapuracaoDoEnem.Apurada, media, Array.AsReadOnly(areas));
    }

    private static AreaDaAvaliacao[] SelecionarAreas(
        AvaliacaoVigente? preliminar, AvaliacaoVigente? vigente, IReadOnlyList<AreaDaAvaliacao> deferidas) =>
        [.. AreaDoEnem.Todas.Select(codigo => SelecionarArea(codigo, preliminar, vigente, deferidas)).OfType<AreaDaAvaliacao>()];

    private static AreaDaAvaliacao? SelecionarArea(
        string codigo, AvaliacaoVigente? preliminar, AvaliacaoVigente? vigente, IReadOnlyList<AreaDaAvaliacao> deferidas)
    {
        AreaDaAvaliacao? original = preliminar?.Areas.Single(a => a.AreaCodigo == codigo);
        AreaDaAvaliacao? atual = vigente?.Areas.Single(a => a.AreaCodigo == codigo);
        IEnumerable<AreaDaAvaliacao> candidatas = deferidas.Where(a => a.AreaCodigo == codigo && Melhora(a, original));
        if (atual is not null && Melhora(atual, original)) candidatas = candidatas.Append(atual);
        return candidatas.OrderByDescending(static a => a.Nota).ThenBy(static a => a.Situacao).FirstOrDefault() ?? atual;
    }

    private static bool Melhora(AreaDaAvaliacao nova, AreaDaAvaliacao? original) =>
        original is null || nova.Nota > original.Nota ||
        (original.Situacao == SituacaoDaProvaNoEnem.Ausente && nova.Situacao == SituacaoDaProvaNoEnem.Presente);

    private static void ConferirEntradas(AvaliacaoVigente? preliminar, AvaliacaoVigente? vigente, IReadOnlyList<AreaDaAvaliacao> deferidas)
    {
        ConferirAvaliacoes(preliminar, vigente);
        if (deferidas.Any(static a => !NotaDaProposta.AreaValida(a.AreaCodigo) || !NotaDaProposta.ValorValido(a.Nota) ||
            !NotaDaProposta.SituacaoValida(a.Situacao)))
            throw new ArgumentException("As notas deferidas devem ter área, situação e nota válidas, com até quatro casas.", nameof(deferidas));
    }

    private static void ConferirAvaliacoes(AvaliacaoVigente? preliminar, AvaliacaoVigente? vigente)
    {
        if ((preliminar is null) != (vigente is null))
            throw new ArgumentException("As duas avaliações devem existir juntas.", nameof(vigente));
        if (preliminar is null || vigente is null) return;
        if (preliminar.InscricaoId != vigente.InscricaoId || preliminar.OfertaCursoId != vigente.OfertaCursoId || preliminar.Edicao != vigente.Edicao)
            throw new ArgumentException("As avaliações devem corresponder à mesma inscrição, oferta e edição.", nameof(vigente));
        if (!Completa(preliminar) || !Completa(vigente))
            throw new ArgumentException("As avaliações devem conter as cinco áreas apuradas.", nameof(vigente));
    }

    private static bool Completa(AvaliacaoVigente avaliacao) =>
        avaliacao.Situacao == SituacaoDaAvaliacao.Apurada && avaliacao.Areas.Count == AreaDoEnem.Todas.Count &&
        AreaDoEnem.Todas.All(codigo => avaliacao.Areas.Count(a => a.AreaCodigo == codigo) == 1);
}
