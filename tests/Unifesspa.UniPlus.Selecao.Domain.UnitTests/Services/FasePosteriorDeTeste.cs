namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que só se conhece depois da fase da etapa, pelo que o teste declarar no cronograma e no catálogo.</summary>
internal static class FasePosteriorDeTeste
{
    /// <summary>Para o teste que não trata das fases: nenhum dado é de fase posterior.</summary>
    internal static DadosDeFasePosterior Nenhuma(ConfiguracaoPublicada configuracao) => Da(configuracao, BancasDaChamadaDeTeste.Etapa(1, null));

    /// <param name="fasesDoCatalogo">Cada dado e o código da fase em que o catálogo o situa.</param>
    internal static DadosDeFasePosterior Da(
        ConfiguracaoPublicada configuracao, EtapaProcesso etapa, params (string Dado, string Fase)[] fasesDoCatalogo) =>
        new(new(configuracao, fasesDoCatalogo.ToDictionary(static dado => dado.Dado, static dado => dado.Fase, StringComparer.Ordinal), []), etapa);
}
