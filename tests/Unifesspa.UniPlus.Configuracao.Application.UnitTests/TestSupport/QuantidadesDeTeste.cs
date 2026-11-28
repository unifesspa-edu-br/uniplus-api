namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>A quantidade de valores dos dados citados nas condições dos testes, sem passar pelo catálogo.</summary>
internal static class QuantidadesDeTeste
{
    /// <summary>Todos os dados informados com um único valor.</summary>
    internal static QuantidadesDosDadosCitados DeUmValor(params string[] dados) =>
        new(dados.ToDictionary(static d => d, static _ => QuantidadeDeValores.ValorUnico, StringComparer.Ordinal));

    /// <summary>Cada dado com a quantidade informada.</summary>
    internal static QuantidadesDosDadosCitados De(params (string Dado, QuantidadeDeValores Quantidade)[] dados) =>
        new(dados.ToDictionary(static d => d.Dado, static d => d.Quantidade, StringComparer.Ordinal));
}
