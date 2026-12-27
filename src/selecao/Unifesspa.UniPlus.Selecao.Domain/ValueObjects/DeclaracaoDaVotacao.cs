namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Os campos declarados para uma votação, completos ou não.</summary>
public sealed record DeclaracaoDaVotacao(int? Quorum, string? Criterio, string? Desempate, string? Encerramento, string? SemUnanimidade)
{
    internal CriterioDeVotacao? CriterioConferido() => Converter<CriterioDeVotacao>(Criterio);
    internal DesempateDaVotacao? DesempateConferido() => Converter<DesempateDaVotacao>(Desempate);
    internal EncerramentoDaVotacao? EncerramentoConferido() => Converter<EncerramentoDaVotacao>(Encerramento);
    internal ResultadoSemUnanimidade? SemUnanimidadeConferido() => Converter<ResultadoSemUnanimidade>(SemUnanimidade);

    internal bool DeclaraAlgo() => CamposDeclarados().Any();

    internal IEnumerable<string> CamposDeclarados()
    {
        if (Quorum is not null) yield return "quorum";
        if (Criterio is not null) yield return "criterio";
        if (Desempate is not null) yield return "desempate";
        if (Encerramento is not null) yield return "encerramento";
        if (SemUnanimidade is not null) yield return "semUnanimidade";
    }

    internal static DeclaracaoDaVotacao Da(RegraDeDeliberacao regra) =>
        new(regra.Quorum, regra.Criterio?.Codigo(), regra.Desempate?.Codigo(), regra.Encerramento?.Codigo(), regra.SemUnanimidade?.Codigo());

    private static T? Converter<T>(string? codigo) where T : struct, Enum =>
        CatalogoDe<T>.TentarObter(codigo, out T valor) ? valor : null;
}
