namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Mappings;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class DadoCandidatoViewTests
{
    [Fact]
    public void Serializar_EixosDoDado_ExibeCodigoERotuloSemAcessores()
    {
        DadoCandidatoView dado = DadoDoCandidatoBuilder.Construir() with
        {
            Formato = CodigoComRotulo<FormatoTexto>.De(FormatoTexto.Livre),
            ComponenteExibicao = CodigoComRotulo<ComponenteDeExibicao>.De(ComponenteDeExibicao.Moeda),
        };
        using JsonDocument documento = JsonDocument.Parse(JsonSerializer.Serialize(dado, JsonSerializerOptions.Web));
        JsonElement raiz = documento.RootElement;

        Codigo(raiz, "formato").Should().Be("LIVRE");
        Codigo(raiz, "escopo").Should().Be("CANDIDATO");
        Codigo(raiz, "componenteExibicao").Should().Be("MOEDA");
        Codigo(raiz, "classificacaoProtecao").Should().Be("PESSOAL");
        Codigo(raiz, "hipoteseLegal").Should().Be("CONSENTIMENTO");
        ConferirAcessores(dado, raiz);
    }

    [Fact]
    public void Serializar_DependenciasVazias_EscreveArrayVazio()
    {
        DadoCandidatoView dado = DadoDoCandidatoBuilder.Construir();
        using JsonDocument documento = JsonDocument.Parse(JsonSerializer.Serialize(dado, JsonSerializerOptions.Web));
        documento.RootElement.GetProperty("dependencias").EnumerateArray().Should().BeEmpty();
    }

    [Fact]
    public void Serializar_DependenciasPreenchidas_EscreveCodigos()
    {
        DadoCandidatoView dado = DadoDoCandidatoBuilder.Construir() with { Dependencias = ["IDADE_MEMBRO_FAMILIA"] };
        using JsonDocument documento = JsonDocument.Parse(JsonSerializer.Serialize(dado, JsonSerializerOptions.Web));
        documento.RootElement.GetProperty("dependencias").EnumerateArray().Select(static item => item.GetString())
            .Should().Equal("IDADE_MEMBRO_FAMILIA");
        JsonSerializer.Deserialize<DadoCandidatoView>(documento, JsonSerializerOptions.Web)!.Dependencias
            .Should().Equal("IDADE_MEMBRO_FAMILIA");
    }

    private static void ConferirAcessores(DadoCandidatoView dado, JsonElement raiz)
    {
        raiz.TryGetProperty("formatoValor", out _).Should().BeFalse();
        raiz.TryGetProperty("classificacaoProtecaoValor", out _).Should().BeFalse();
        dado.ClassificacaoProtecaoValor.Should().Be(ClassificacaoDeProtecao.Pessoal);
    }

    private static string? Codigo(JsonElement raiz, string campo)
    {
        JsonElement eixo = raiz.GetProperty(campo);
        eixo.GetProperty("rotulo").GetString().Should().NotBeNullOrWhiteSpace();
        return eixo.GetProperty("codigo").GetString();
    }
}
