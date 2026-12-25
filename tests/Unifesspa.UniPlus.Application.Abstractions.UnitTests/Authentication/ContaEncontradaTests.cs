namespace Unifesspa.UniPlus.Application.Abstractions.UnitTests.Authentication;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

public sealed class ContaEncontradaTests
{
    [Fact(DisplayName = "O texto da conta encontrada não imprime o identificador, o nome, o e-mail nem o emissor")]
    public void ToString_NaoImprimeDadoDaConta()
    {
        ContaEncontrada conta = new("https://identidade.exemplo/realms/teste", "conta-de-teste-1", "Pessoa Exemplo", "pessoa@instituicao.test");

        string texto = conta.ToString();

        texto.Should().NotContain("conta-de-teste-1").And.NotContain("Pessoa Exemplo").And.NotContain("identidade.exemplo").And.NotContain("instituicao.test");
    }

    [Fact(DisplayName = "A falha da consulta de contas tem mensagem fixa e não guarda causa interna")]
    public void ContasIndisponiveis_TemMensagemFixaSemCausaInterna()
    {
        ContasIndisponiveisException falha = new();

        falha.Message.Should().Be("A consulta de contas não está disponível no momento.");
        falha.InnerException.Should().BeNull();
    }
}
