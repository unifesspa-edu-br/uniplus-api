namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

/// <summary>
/// O enquadramento de cada condição da regra de homologação para uma inscrição (UNI-REQ-0265), por alternativa e condição, e
/// os dados calculados que ela ainda não gravou.
/// </summary>
internal sealed record EnquadramentoDaInscricao(IReadOnlyList<IReadOnlyList<Ternario>> PorCondicao, IReadOnlyList<DadoCalculadoAGravar> CalculadosAGravar)
{
    /// <summary>A regra sem enquadramento: toda condição se aplica a toda inscrição.</summary>
    internal static EnquadramentoDaInscricao TodasSeAplicam(RegraDeHomologacaoDasInscricoes regra) => new(Avaliar(regra, static _ => Ternario.Verdadeiro), []);

    internal static EnquadramentoDaInscricao De(RegraDeHomologacaoDasInscricoes regra, DadosResolvidosDaInscricao resolvidos) =>
        new(Avaliar(regra, condicao => condicao.Enquadramento?.Avaliar(resolvidos.Dados) ?? Ternario.Verdadeiro), resolvidos.CalculadosAGravar);

    internal static string[] DadosCitados(RegraDeHomologacaoDasInscricoes regra) =>
        [.. regra.Alternativas.SelectMany(static alternativa => alternativa.Condicoes)
            .SelectMany(static condicao => condicao.Enquadramento?.DadosCitados ?? []).Distinct(StringComparer.Ordinal)];

    private static IReadOnlyList<IReadOnlyList<Ternario>> Avaliar(RegraDeHomologacaoDasInscricoes regra, Func<CondicaoDeHomologacao, Ternario> avaliar) =>
        [.. regra.Alternativas.Select(alternativa => (IReadOnlyList<Ternario>)[.. alternativa.Condicoes.Select(avaliar)])];
}
