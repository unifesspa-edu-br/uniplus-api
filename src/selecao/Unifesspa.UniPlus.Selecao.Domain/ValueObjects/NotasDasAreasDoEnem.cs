namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// A nota e a presença em cada uma das cinco áreas de uma edição do ENEM, como um cálculo as usou. É dado pessoal: a representação em
/// texto não mostra nenhuma nota.
/// </summary>
public sealed record NotasDasAreasDoEnem
{
    public const int Casas = 3;

    public decimal Redacao { get; private init; }
    public SituacaoDaProvaNoEnem SituacaoDaRedacao { get; private init; }
    public decimal CienciasDaNatureza { get; private init; }
    public SituacaoDaProvaNoEnem SituacaoDeCienciasDaNatureza { get; private init; }
    public decimal CienciasHumanas { get; private init; }
    public SituacaoDaProvaNoEnem SituacaoDeCienciasHumanas { get; private init; }
    public decimal Linguagens { get; private init; }
    public SituacaoDaProvaNoEnem SituacaoDeLinguagens { get; private init; }
    public decimal Matematica { get; private init; }
    public SituacaoDaProvaNoEnem SituacaoDeMatematica { get; private init; }

    private NotasDasAreasDoEnem()
    {
    }

    /// <param name="areas">As cinco áreas, em qualquer ordem.</param>
    /// <exception cref="ArgumentException">Falta ou se repete uma área, ou há nota que a coluna do banco não guardaria sem arredondar.</exception>
    public static NotasDasAreasDoEnem De(IReadOnlyCollection<AreaDaAvaliacao> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);
        if (areas.Count != AreaDoEnem.Todas.Count || !areas.Select(static area => area.AreaCodigo).ToHashSet(StringComparer.Ordinal).SetEquals(AreaDoEnem.Todas))
            throw new ArgumentException("As notas precisam ser as das cinco áreas do ENEM, uma de cada.", nameof(areas));
        if (areas.Any(static area => area.Nota is < 0 or > EscalaDaNotaDoEnem.Maxima || decimal.Round(area.Nota, Casas) != area.Nota))
            throw new ArgumentException($"A nota de uma área do ENEM fica entre 0 e {EscalaDaNotaDoEnem.Maxima}, com até {Casas} casas decimais.", nameof(areas));
        return Montar(areas.ToDictionary(static area => area.AreaCodigo, StringComparer.Ordinal));
    }

    private static NotasDasAreasDoEnem Montar(Dictionary<string, AreaDaAvaliacao> areas) => new()
    {
        Redacao = areas[AreaDoEnem.Redacao].Nota,
        SituacaoDaRedacao = areas[AreaDoEnem.Redacao].Situacao,
        CienciasDaNatureza = areas[AreaDoEnem.CienciasDaNatureza].Nota,
        SituacaoDeCienciasDaNatureza = areas[AreaDoEnem.CienciasDaNatureza].Situacao,
        CienciasHumanas = areas[AreaDoEnem.CienciasHumanas].Nota,
        SituacaoDeCienciasHumanas = areas[AreaDoEnem.CienciasHumanas].Situacao,
        Linguagens = areas[AreaDoEnem.Linguagens].Nota,
        SituacaoDeLinguagens = areas[AreaDoEnem.Linguagens].Situacao,
        Matematica = areas[AreaDoEnem.Matematica].Nota,
        SituacaoDeMatematica = areas[AreaDoEnem.Matematica].Situacao,
    };

    /// <summary>As cinco áreas, na ordem de <see cref="AreaDoEnem.Todas"/>.</summary>
    public IReadOnlyList<AreaDaAvaliacao> PorArea() =>
    [
        new(AreaDoEnem.Redacao, Redacao, SituacaoDaRedacao),
        new(AreaDoEnem.CienciasDaNatureza, CienciasDaNatureza, SituacaoDeCienciasDaNatureza),
        new(AreaDoEnem.CienciasHumanas, CienciasHumanas, SituacaoDeCienciasHumanas),
        new(AreaDoEnem.Linguagens, Linguagens, SituacaoDeLinguagens),
        new(AreaDoEnem.Matematica, Matematica, SituacaoDeMatematica),
    ];

    public override string ToString() => nameof(NotasDasAreasDoEnem);
}
