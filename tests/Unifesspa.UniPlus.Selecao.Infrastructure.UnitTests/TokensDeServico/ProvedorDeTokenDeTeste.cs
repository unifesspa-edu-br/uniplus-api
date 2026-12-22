namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Selecao.Infrastructure.TokensDeServico;

/// <summary>Provedor de um serviço qualquer, para provar o que não depende do Geo.</summary>
internal sealed class ProvedorDeTokenDeTeste(RedeSimulada rede, CredencialDeServico credencial)
    : ProvedorDeTokenDeServico(
        ProvedorDoGeoDeTeste.ClientesSobre(rede, NomeDoClienteHttp),
        NomeDoClienteHttp,
        credencial,
        NullLogger.Instance,
        TimeProvider.System)
{
    private const string NomeDoClienteHttp = "autenticacao-de-teste";

    public static CredencialDeServico Credencial(string clientId, string? escopo = null) => new()
    {
        Servico = "serviço de teste",
        Secao = "Teste:OAuth",
        EnderecoDoToken = RespostasSimuladas.EnderecoDoToken,
        ClientId = clientId,
        Segredo = $"segredo-de-{clientId}",
        Escopo = escopo,
        MargemDeRenovacao = TimeSpan.FromSeconds(30),
    };

    protected override Exception CriarFalha(string mensagem, Exception? causa) => new InvalidOperationException(mensagem, causa);
}
