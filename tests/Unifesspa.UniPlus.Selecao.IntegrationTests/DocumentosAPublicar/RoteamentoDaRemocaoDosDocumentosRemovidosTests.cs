namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.API;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;

using Wolverine;
using Wolverine.Configuration;
using Wolverine.Postgresql.Transport;
using Wolverine.Runtime;

/// <summary>
/// O roteamento da mensagem que remove os objetos do armazenamento dos documentos removidos: ela vai para a fila
/// PostgreSQL própria, que tem listener, e é agendada com três dias de atraso para o verificador não gravar depois da limpeza.
/// </summary>
public sealed class RoteamentoDaRemocaoDosDocumentosRemovidosTests
{
    // O transporte PostgreSQL grava o nome da fila com sublinhado no lugar do hífen.
    private const string NomeDaFilaNoTransporte = "selecao_remocao_arquivos_rascunho";

    private static Endpoint EndpointDaFila()
    {
        IConfiguration configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["RabbitMq:Uri"] = "amqp://localhost:5672" })
            .Build();
        WolverineOptions opts = new();
        SelecaoMessagingRegistration.ConfigurarRouting(opts, configuracao, srClient: null);

        Endpoint fila = opts.Transports.GetOrCreate<PostgresqlTransport>().Endpoints().Single(e => e.Uri.Host == NomeDaFilaNoTransporte);

        return Compilado(fila, opts);
    }

    // A configuração da fila é aplicada na compilação do endpoint, na subida do Wolverine; sem compilar, o teste leria o
    // padrão e não o efetivo.
    private static Endpoint Compilado(Endpoint endpoint, WolverineOptions opts)
    {
        IWolverineRuntime runtime = Substitute.For<IWolverineRuntime>();
        runtime.Options.Returns(opts);
        endpoint.Compile(runtime);

        return endpoint;
    }

    [Fact(DisplayName = "A fila da remoção dos arquivos dos documentos removidos tem listener")]
    public void FilaDaRemocao_TemListener() => EndpointDaFila().IsListener.Should().BeTrue();

    [Fact(DisplayName = "A mensagem sai agendada para três dias depois, quando o verificador já não grava a cópia")]
    public void MensagemDaRemocao_SaiAgendadaParaDepoisDoAtrasoDeLimpeza()
    {
        Envelope envelope = new(new RemoverArquivosDosDocumentosRemovidos(["chave"]));
        DateTimeOffset antes = DateTimeOffset.UtcNow;

        foreach (IEnvelopeRule regra in EndpointDaFila().OutgoingRules)
        {
            regra.Modify(envelope);
        }

        envelope.ScheduledTime.Should().BeOnOrAfter(antes + RemoverArquivosDosDocumentosRemovidos.Atraso)
            .And.BeOnOrBefore(DateTimeOffset.UtcNow + RemoverArquivosDosDocumentosRemovidos.Atraso);
    }
}
