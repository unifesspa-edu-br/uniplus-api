namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests.TextoFormatado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

public sealed class AninhamentoDoTextoFormatadoTests
{
    [Theory]
    [InlineData('>')]
    [InlineData('[')]
    public void Conferir_AninhamentoExtremo_RecusaSemEstouro(char marcador)
    {
        string texto = new string(marcador, 20_000);
        IReadOnlyList<RecusaDoTextoFormatado> recusas = new ConferenciaDoTextoFormatado().Conferir(texto);
        recusas.Should().ContainSingle().Which.Should().Be(new RecusaDoTextoFormatado(1, MotivoDaRecusaDoTextoFormatado.AninhamentoExcessivo));
        recusas[0].Mensagem.Should().Be("Marcações aninhadas demais; simplifique o texto.");
    }

    [Fact]
    public void Conferir_MuitosAsteriscos_Termina()
    {
        _ = new ConferenciaDoTextoFormatado().Conferir(new string('*', 20_000));
    }
}
