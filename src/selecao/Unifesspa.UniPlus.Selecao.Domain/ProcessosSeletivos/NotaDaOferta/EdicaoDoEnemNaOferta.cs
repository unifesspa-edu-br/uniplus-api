namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma edição do ENEM indicada pela pessoa candidata, com a média pelos pesos do curso da oferta. Só existe quando a consulta ao INEP já
/// terminou para a pessoa: com resultado ou sem resultado.
/// </summary>
public sealed record EdicaoDoEnemNaOferta
{
    /// <summary>Sem resultado no retorno do INEP, a média e as notas informadas são de uma importação que deixou de valer e são descartadas.</summary>
    /// <exception cref="ArgumentException">
    /// A consulta ao INEP não terminou, a evidência é de outra edição, ou falta a média ou a nota de alguma das cinco áreas numa edição com resultado.
    /// </exception>
    public EdicaoDoEnemNaOferta(
        EdicaoDoEnemDaNota edicao, EvidenciaDoRetornoDoInep retorno, MediaPonderada? media, IReadOnlyList<AreaDaAvaliacao> areas)
    {
        ArgumentNullException.ThrowIfNull(edicao);
        ArgumentNullException.ThrowIfNull(retorno);
        ArgumentNullException.ThrowIfNull(areas);
        if (retorno.EdicaoDoExame != edicao.Ano)
            throw new ArgumentException("A evidência do retorno do INEP é de outra edição do ENEM.", nameof(retorno));
        (Edicao, Retorno) = (edicao, retorno);
        (Media, Areas) = retorno.Forma switch
        {
            FormaDaEvidenciaDoInep.ComResultado when media is not null && TemAsCincoAreas(areas) => (media, areas.ToArray()),
            FormaDaEvidenciaDoInep.ComResultado => throw new ArgumentException("A edição com resultado precisa da média e da nota de cada uma das cinco áreas.", nameof(areas)),
            FormaDaEvidenciaDoInep.SemResultado => ((MediaPonderada?)null, Array.Empty<AreaDaAvaliacao>()),
            _ => throw new ArgumentException($"A evidência do retorno do INEP ainda não permite o cálculo: {retorno.Forma}.", nameof(retorno)),
        };
    }

    public EdicaoDoEnemDaNota Edicao { get; }
    public EvidenciaDoRetornoDoInep Retorno { get; }
    public MediaPonderada? Media { get; }
    public IReadOnlyList<AreaDaAvaliacao> Areas { get; }

    // Sem a nota de uma área, o corte e o desempate por ela deixariam de valer sem aviso.
    private static bool TemAsCincoAreas(IReadOnlyList<AreaDaAvaliacao> areas) =>
        areas.Count == AreaDoEnem.Todas.Count &&
        areas.Select(static area => area.AreaCodigo).ToHashSet(StringComparer.Ordinal).SetEquals(AreaDoEnem.Todas);
}
