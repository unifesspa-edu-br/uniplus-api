namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using Xunit;

public sealed class ContextoDosDadosTests
{
    [Fact]
    public void SerializarDadosDerivados_DadoPresente_EscreveRotulosDeclarados()
    {
        DadoDerivadoCongelado dado = new("DADO", "Dado", "Descrição", null, TipoDoDado.Texto,
            QuantidadeDeValores.ValorUnico, "INTERNO", "HIPOTESE", "Finalidade");

        JsonNode contexto = SerializacaoDosDados.SerializarDadosDerivados(new Dictionary<string, DadoDerivadoCongelado> { [dado.Codigo] = dado })[0]!["contexto"]!;

        contexto["tipoRotulo"]!.GetValue<string>().Should().Be(dado.Dominio.Rotulo());
        contexto["quantidadeDeValoresRotulo"]!.GetValue<string>().Should().Be(dado.Cardinalidade.Rotulo());
    }

    [Fact]
    public void SerializarMetadadosDados_MetadadoPresente_EscreveRotulosDeclarados()
    {
        MetadadoDadoCongelado metadado = new("DADO", TipoDoDado.Texto, OrigemDado.Declarado,
            QuantidadeDeValores.ValorUnico, "INSCRICAO", "DADO", null, null);

        JsonNode contexto = SerializacaoDosDados.SerializarMetadadosDados(new Dictionary<string, MetadadoDadoCongelado> { [metadado.Codigo] = metadado })[0]!["contexto"]!;

        contexto["tipoRotulo"]!.GetValue<string>().Should().Be(metadado.Dominio.Rotulo());
        contexto["origemRotulo"]!.GetValue<string>().Should().Be(metadado.Origem.Rotulo());
        contexto["quantidadeDeValoresRotulo"]!.GetValue<string>().Should().Be(metadado.Cardinalidade.Rotulo());
    }
}
