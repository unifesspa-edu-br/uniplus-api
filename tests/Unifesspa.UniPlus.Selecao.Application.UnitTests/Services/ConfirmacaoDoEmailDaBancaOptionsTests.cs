namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class ConfirmacaoDoEmailDaBancaOptionsTests
{
    private readonly ConfirmacaoDoEmailDaBancaOptionsValidator _validador = new();

    [Fact(DisplayName = "Sem configuração o código não é enviado nem exigido")]
    public void Padrao_EhIndisponivel()
    {
        ConfirmacaoDoEmailDaBancaOptions opcoes = new();

        opcoes.Pedido().Should().Be(PedidoDeConfirmacaoDoEmail.Indisponivel);
        _validador.Validate(Options.DefaultName, opcoes).Succeeded.Should().BeTrue();
    }

    [Theory(DisplayName = "Os três valores da chave são aceitos")]
    [InlineData("INDISPONIVEL")]
    [InlineData("OPCIONAL")]
    [InlineData("OBRIGATORIO")]
    public void Valor_Conhecido_Aceita(string valor) =>
        _validador.Validate(Options.DefaultName, new() { PedidoDeConfirmacao = valor }).Succeeded.Should().BeTrue();

    [Theory(DisplayName = "O valor desconhecido impede a partida com a lista dos aceitos")]
    [InlineData("opcional")]
    [InlineData("SIM")]
    [InlineData("")]
    public void Valor_Desconhecido_Recusa(string valor) =>
        _validador.Validate(Options.DefaultName, new() { PedidoDeConfirmacao = valor })
            .FailureMessage.Should().Contain("INDISPONIVEL, OPCIONAL ou OBRIGATORIO");
}
