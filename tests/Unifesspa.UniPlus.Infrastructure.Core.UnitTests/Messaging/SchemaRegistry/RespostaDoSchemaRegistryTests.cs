namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Messaging.SchemaRegistry;

using System.Net;
using System.Net.Sockets;
using System.Text;

using AwesomeAssertions;

using Confluent.SchemaRegistry;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging.SchemaRegistry;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

/// <summary>
/// O registro com o cliente real contra um servidor que atende na porta: a resposta cortada é indisponibilidade, como a
/// conexão recusada, e a resposta completa que recusa o schema propaga.
/// </summary>
public sealed class RespostaDoSchemaRegistryTests
{
    private const string RecursoAvro = "Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Messaging.SchemaRegistry.Resources.TestSchema.avsc";
    private const string CabecalhoSemOCorpo = "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 50\r\n\r\n";
    private const string Recusa =
        "HTTP/1.1 409 Conflict\r\nContent-Type: application/json\r\nContent-Length: 47\r\nConnection: close\r\n\r\n{\"error_code\":409,\"message\":\"schema recusado.\"}";

    [Theory(DisplayName = "A conexão encerrada antes do fim da resposta vira Schema Registry indisponível")]
    [InlineData("")]
    [InlineData(CabecalhoSemOCorpo)]
    public async Task RespostaCortada_ViraIndisponivel(string enviado)
    {
        using ColetorDeRegistros registros = new();

        ResultadoDoRegistroDeSchema resultado = await RegistrarContraAsync(enviado, registros);

        resultado.Should().Be(ResultadoDoRegistroDeSchema.SchemaRegistryIndisponivel);
        registros.Linhas.Should().ContainSingle().Which.Should().Contain(
            nameof(HttpRequestError.ResponseEnded), "a causa é a resposta cortada, e não demora nem conexão recusada");
    }

    [Fact(DisplayName = "A resposta completa que recusa o schema propaga")]
    public async Task RespostaQueRecusa_Propaga()
    {
        using ColetorDeRegistros registros = new();

        Func<Task> acao = () => RegistrarContraAsync(Recusa, registros);

        (await acao.Should().ThrowAsync<SchemaRegistryException>()).Which.Status.Should().Be(HttpStatusCode.Conflict);
    }

    private static async Task<ResultadoDoRegistroDeSchema> RegistrarContraAsync(string enviado, ColetorDeRegistros registros)
    {
        using CancellationTokenSource encerrar = new();
        using TcpListener servidor = new(IPAddress.Loopback, 0);
        servidor.Start();
        Task atendimento = AtenderAsync(servidor, enviado, encerrar.Token);

        try
        {
            return await RegistrarEmAsync($"http://{servidor.LocalEndpoint}", registros);
        }
        finally
        {
            await encerrar.CancelAsync();
            await atendimento;
        }
    }

    private static async Task<ResultadoDoRegistroDeSchema> RegistrarEmAsync(string endereco, ColetorDeRegistros registros)
    {
        using LoggerFactory registro = new([registros]);
        using CachedSchemaRegistryClient cliente = new(new SchemaRegistryConfig { Url = endereco });
        RegistradorDeSchema registrador = new(
            cliente, Substitute.For<ILeitorDaRegraDeCompatibilidadeDoSubject>(), registro.CreateLogger<RegistradorDeSchema>());

        return await registrador.RegistrarAsync(new("documento-v1", RecursoAvro, typeof(RespostaDoSchemaRegistryTests).Assembly), default);
    }

    private static async Task AtenderAsync(TcpListener servidor, string enviado, CancellationToken encerrar)
    {
        try
        {
            while (true)
            {
                using TcpClient conexao = await servidor.AcceptTcpClientAsync(encerrar);
                await ResponderAsync(conexao, enviado, encerrar);
            }
        }
        catch (OperationCanceledException)
        {
            // O teste terminou.
        }
    }

    // Lê o pedido inteiro antes de encerrar: fechar com dados por ler reiniciaria a conexão, que é outra falha.
    private static async Task ResponderAsync(TcpClient conexao, string enviado, CancellationToken encerrar)
    {
        NetworkStream canal = conexao.GetStream();
        using StreamReader leitor = new(canal, Encoding.UTF8, leaveOpen: true);
        int tamanhoDoCorpo = 0;
        while (await leitor.ReadLineAsync(encerrar) is { Length: > 0 } linha)
        {
            if (linha.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) tamanhoDoCorpo = int.Parse(linha["Content-Length:".Length..], System.Globalization.CultureInfo.InvariantCulture);
        }

        await leitor.ReadBlockAsync(new char[tamanhoDoCorpo], encerrar);
        await canal.WriteAsync(Encoding.UTF8.GetBytes(enviado), encerrar);
    }
}
