namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Regras.UnitTests.Formularios.PortavelDeTeste;

public sealed class TiposDeDeficienciaTests
{
    [Fact]
    public void Avaliar_DoisTiposOfertados_AceitaALista()
    {
        AvaliacaoFormulario avaliacao = Avaliar(Formulario(Campo()), Respostas(("TIPO_DEFICIENCIA", JsonSerializer.SerializeToElement(new[] { "AUDITIVA", "VISUAL" }))));

        avaliacao.RecusasDasEscolhas.Should().BeEmpty();
        avaliacao.Dados["TIPO_DEFICIENCIA"].Estado.Should().Be(EstadoDado.Resolvido);
        avaliacao.Dados["TIPO_DEFICIENCIA"].Valor!.Value.GetArrayLength().Should().Be(2);
    }

    [Fact]
    public void Avaliar_ListaVaziaObrigatoria_MantemRespostaPendente()
    {
        AvaliacaoFormulario avaliacao = Avaliar(Formulario(Campo()), Respostas(("TIPO_DEFICIENCIA", JsonSerializer.SerializeToElement(Array.Empty<string>()))));

        avaliacao.Itens.Single().Obrigatorio.Should().Be(Ternario.Verdadeiro);
        avaliacao.Dados["TIPO_DEFICIENCIA"].Estado.Should().Be(EstadoDado.Indeterminado);
    }

    private static ItemPortavel Campo() => Item("TIPO_DEFICIENCIA", obrigatoriedade: "SEMPRE", oferta: ["AUDITIVA", "VISUAL"]) with { Multivalorado = true };
}
