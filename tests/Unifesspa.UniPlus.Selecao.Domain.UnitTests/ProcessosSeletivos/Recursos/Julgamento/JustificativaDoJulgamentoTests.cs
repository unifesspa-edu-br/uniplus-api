namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>A justificativa é obrigatória, tem limite de tamanho e não aparece no texto do pedido.</summary>
public sealed class JustificativaDoJulgamentoTests
{
    [Theory]
    [InlineData(1, true)]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void EhValida_ConfereOTamanhoSemOsEspacosDasPontas(int caracteres, bool valida) =>
        JustificativaDoJulgamento.EhValida($"  {new string('ã', caracteres)}  ").Should().Be(valida);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \n ")]
    [InlineData("texto\0texto")]
    public void EhValida_SemTextoOuComCaractereNulo_Recusa(string? texto) =>
        JustificativaDoJulgamento.EhValida(texto).Should().BeFalse();

    [Fact]
    public void ToString_DoPedidoDeDecisao_NaoTrazAJustificativa()
    {
        PedidoDeDecisao pedido = new(Guid.CreateVersion7(), Guid.CreateVersion7(), JulgamentoDeTeste.Justificativa);

        pedido.ToString().Should().Contain(pedido.PropostaId.ToString()).And.NotContain(JulgamentoDeTeste.Justificativa);
    }
}
