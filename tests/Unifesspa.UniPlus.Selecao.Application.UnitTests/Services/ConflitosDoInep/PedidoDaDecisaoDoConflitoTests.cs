namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConflitosDoInep;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PedidoDaDecisaoDoConflitoTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("texto\0inválido")]
    public void ConferirJustificativa_TextoInvalido_Recusa(string? texto)
    {
        Result<TextoSensivel> resultado = new PedidoDaDecisaoDoConflito(1, texto).ConferirJustificativa();
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.JustificativaDaEscolhaInvalida);
    }

    [Theory]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void ConferirJustificativa_LimiteDeCaracteres_RespeitaLimite(int tamanho, bool valido)
    {
        Result<TextoSensivel> resultado = new PedidoDaDecisaoDoConflito(1, new string('a', tamanho)).ConferirJustificativa();
        resultado.IsSuccess.Should().Be(valido);
    }

    [Fact]
    public void ConferirJustificativa_TextoComEspacos_Normaliza()
    {
        Result<TextoSensivel> resultado = new PedidoDaDecisaoDoConflito(1, "  escolha fictícia  ").ConferirJustificativa();
        resultado.Value!.MesmoTexto(TextoSensivel.Criar("escolha fictícia")).Should().BeTrue();
    }
}
