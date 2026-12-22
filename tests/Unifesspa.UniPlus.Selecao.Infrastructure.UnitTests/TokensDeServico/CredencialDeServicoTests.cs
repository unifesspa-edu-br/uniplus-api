namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.TokensDeServico;

public sealed class CredencialDeServicoTests
{
    [Fact]
    public void ToString_IdentificaOClienteSemOSegredo()
    {
        CredencialDeServico credencial = ProvedorDeTokenDeTeste.Credencial("cliente-a");

        string texto = credencial.ToString();

        texto.Should().Be("CredencialDeServico { Servico = serviço de teste, ClientId = cliente-a }");
        texto.Should().NotContain(credencial.Segredo);
    }
}
