namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.HealthChecks;

using System.Net;
using System.Net.Sockets;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

public sealed class VerificacaoDasChavesComVaultIndisponivelTests
{
    private static readonly TimeSpan TempoLimiteDaVerificacao = TimeSpan.FromSeconds(3);

    [Fact]
    public async Task Verificar_PortaFechada_DegradadoDentroDoTempoLimite()
    {
        using TcpListener servidor = new(IPAddress.Loopback, 0);
        servidor.Start();
        string endereco = EnderecoDe(servidor);
        servidor.Stop();

        await ConferirDegradadoNoTempoLimiteAsync(endereco, "sem conexão com o Vault");
    }

    /// <summary>O sistema aceita a conexão na fila do servidor, e ninguém responde.</summary>
    [Fact]
    public async Task Verificar_ServidorQueAceitaENaoResponde_DegradadoDentroDoTempoLimite()
    {
        using TcpListener servidor = new(IPAddress.Loopback, 0);
        servidor.Start();

        await ConferirDegradadoNoTempoLimiteAsync(EnderecoDe(servidor), "sem resposta no prazo");
    }

    private static string EnderecoDe(TcpListener servidor) => $"http://127.0.0.1:{((IPEndPoint)servidor.LocalEndpoint).Port}";

    private static async Task ConferirDegradadoNoTempoLimiteAsync(string endereco, string motivo)
    {
        await using ServiceProvider provedor = ServicosDaVerificacaoDasChaves.CriarProvedor(endereco);

        HealthReportEntry resultado = await provedor.VerificarAsync();

        resultado.Status.Should().Be(HealthStatus.Degraded);
        resultado.Description.Should().Contain(motivo).And.NotContain(endereco);
        resultado.Duration.Should().BeLessThan(TempoLimiteDaVerificacao);
    }
}
