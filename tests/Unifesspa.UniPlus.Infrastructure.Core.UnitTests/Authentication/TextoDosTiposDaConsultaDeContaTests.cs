namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Authentication;

/// <summary>
/// O texto de cada tipo que carrega CPF, dado da conta ou token não imprime nenhum desses valores: o texto de um objeto
/// pode ir parar em registro de execução, em exceção e em rastreamento.
/// </summary>
public sealed class TextoDosTiposDaConsultaDeContaTests
{
    private const string CpfFicticio = "52998224725";
    private const string ContaFicticia = "conta-de-teste-1";
    private const string NomeFicticio = "Pessoa Exemplo";
    private const string TokenFicticio = "token-de-teste-do-cliente-de-servico";

    [Fact(DisplayName = "O texto do pedido enviado ao Keycloak não imprime o CPF")]
    public void PedidoDaConsulta_ToString_NaoImprimeOCpf()
    {
        ContasPorCpfNoKeycloak.PedidoDaConsulta pedido = new(CpfFicticio);

        pedido.ToString().Should().Be(nameof(ContasPorCpfNoKeycloak.PedidoDaConsulta)).And.NotContain(CpfFicticio);
    }

    [Fact(DisplayName = "O texto da conta lida do Keycloak não imprime o identificador nem o nome")]
    public void ContaDoKeycloak_ToString_NaoImprimeDadoDaConta()
    {
        ContasPorCpfNoKeycloak.ContaDoKeycloak conta = new() { ContaId = ContaFicticia, Nome = NomeFicticio };

        conta.ToString().Should().Be(nameof(ContasPorCpfNoKeycloak.ContaDoKeycloak)).And.NotContain(ContaFicticia).And.NotContain(NomeFicticio);
    }

    [Fact(DisplayName = "O texto do token guardado não imprime o valor do token")]
    public void TokenGuardado_ToString_NaoImprimeOToken()
    {
        TokenDeServicoDasContas.TokenGuardado guardado = new(TokenFicticio, DateTimeOffset.UnixEpoch);

        guardado.ToString().Should().Be(nameof(TokenDeServicoDasContas.TokenGuardado)).And.NotContain(TokenFicticio);
    }

    [Fact(DisplayName = "O texto da resposta do pedido de token não imprime o token")]
    public void RespostaDoToken_ToString_NaoImprimeOToken()
    {
        TokenDeServicoDasContas.RespostaDoToken resposta = new() { AccessToken = TokenFicticio, ExpiresInSeconds = 300 };

        resposta.ToString().Should().Be(nameof(TokenDeServicoDasContas.RespostaDoToken)).And.NotContain(TokenFicticio);
    }
}
