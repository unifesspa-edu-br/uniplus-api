namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

/// <summary>A regra de divisão de votos da etapa é copiada como foi escrita, inclusive o código que o domínio não conhece; a ausente fica nula.</summary>
public sealed class RegraDeDivisaoDeVotosDasEtapasDoDocumentoLidasTests
{
    private static string? Lida(string etapa) =>
        EtapasDoDocumentoLidas.De(JsonNode.Parse($"[{etapa}]")).Single().RegraDeDivisaoDeVotos;

    [Fact(DisplayName = "O código oficial é copiado como foi escrito")]
    public void Codigo_CopiadoComoEscrito() =>
        Lida("""{ "chave": "etapa", "regraDeDivisaoDeVotos": "RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA" }""").Should().Be("RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA");

    [Fact(DisplayName = "O código desconhecido chega ao domínio sem ser trocado, para ser recusado com as demais causas")]
    public void CodigoDesconhecido_ChegaComoEscrito() =>
        Lida("""{ "chave": "etapa", "regraDeDivisaoDeVotos": "OUTRA_REGRA" }""").Should().Be("OUTRA_REGRA");

    [Fact(DisplayName = "A etapa sem a chave, ou com null, fica sem regra")]
    public void Ausente_FicaNula()
    {
        Lida("""{ "chave": "etapa" }""").Should().BeNull();
        Lida("""{ "chave": "etapa", "regraDeDivisaoDeVotos": null }""").Should().BeNull();
    }
}
