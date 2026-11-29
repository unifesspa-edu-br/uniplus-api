namespace Unifesspa.UniPlus.Regras.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class ClausulaDnfNormalizacaoTests
{
    private const string Composto = "Marabá";
    private const string Decomposto = "Maraba\u0301";

    [Theory(DisplayName = "Formas composta e decomposta do mesmo município são iguais em todos os operadores")]
    [InlineData(Operador.Igual, true)]
    [InlineData(Operador.Diferente, false)]
    [InlineData(Operador.AlgumDe, true)]
    [InlineData(Operador.NenhumDe, false)]
    public void Avaliar_FormasUnicodeEquivalentes_RetornaResultadoEsperado(Operador operador, bool esperado)
    {
        Avaliar(operador, Decomposto, Composto).Should().Be(esperado);
        Avaliar(operador, Composto, Decomposto).Should().Be(esperado);
    }

    [Theory(DisplayName = "Municípios com outra letra ou outro acento continuam diferentes")]
    [InlineData(Operador.Igual, false)]
    [InlineData(Operador.Diferente, true)]
    [InlineData(Operador.AlgumDe, false)]
    [InlineData(Operador.NenhumDe, true)]
    public void Avaliar_TextosDiferentes_RetornaResultadoEsperado(Operador operador, bool esperado)
    {
        Avaliar(operador, "Maraba", Composto).Should().Be(esperado);
        Avaliar(operador, "Marabâ", Composto).Should().Be(esperado);
        Avaliar(operador, "Maracá", Composto).Should().Be(esperado);
    }

    [Theory(DisplayName = "Formas Unicode equivalentes também coincidem em respostas multivaloradas")]
    [InlineData(Operador.Igual, true)]
    [InlineData(Operador.Diferente, false)]
    [InlineData(Operador.AlgumDe, true)]
    [InlineData(Operador.NenhumDe, false)]
    public void Avaliar_RespostaMultivalorada_RetornaResultadoEsperado(Operador operador, bool esperado)
    {
        Avaliar(operador, new[] { Decomposto }, Composto).Should().Be(esperado);
        Avaliar(operador, new[] { Composto }, Decomposto).Should().Be(esperado);
    }

    private static bool Avaliar(Operador operador, object resposta, string configurado)
    {
        object valor = operador is Operador.AlgumDe or Operador.NenhumDe ? new[] { configurado } : configurado;
        CondicaoDnf condicao = CondicaoDnf.Criar("MUNICIPIO", operador, JsonSerializer.SerializeToElement(valor)).Value!;
        ClausulaDnf clausula = ClausulaDnf.Criar([condicao]).Value!;
        Dictionary<string, FatoResolvido> fatos = new()
        {
            ["MUNICIPIO"] = FatoResolvido.Resolvido(JsonSerializer.SerializeToElement(resposta)),
        };
        Ternario resultado = clausula.Avaliar(fatos);
        resultado.Should().NotBe(Ternario.Indeterminado);
        return resultado == Ternario.Verdadeiro;
    }
}
