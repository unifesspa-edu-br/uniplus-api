namespace Unifesspa.UniPlus.Verificador.Configuracao;

using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Armazenamento;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine;
using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.RabbitMQ;
using Wolverine.RabbitMQ.Internal;

/// <summary>Filas, paralelismo e política de erro do verificador (ADR-0146).</summary>
public static class ConfiguracaoDoWolverine
{
    /// <summary>As esperas das três novas tentativas quando o clamd ou o armazenamento não respondem.</summary>
    public static readonly TimeSpan[] EsperasEntreTentativas =
        [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)];

    /// <summary>
    /// O prazo de cada tentativa do pedido de verificação. Precisa ser maior que a soma dos prazos do que o pedido faz:
    /// a leitura do PDF (10 segundos, uma de cada vez, e por isso até 30 segundos a mais de espera pelas anteriores com o
    /// paralelismo padrão de 4), o antivírus (<see cref="ClamdOptions.TimeoutSegundos"/>) e o armazenamento. Se ele
    /// vence antes, a falha chega como cancelamento, que não é tentado de novo.
    /// </summary>
    public static readonly TimeSpan PrazoDoPedidoDeVerificacao = TimeSpan.FromMinutes(3);

    // A parte do prazo do pedido que o antivírus não pode ocupar.
    private static readonly TimeSpan ReservaDaLeituraEDoArmazenamento = TimeSpan.FromMinutes(1);

    /// <summary>O maior prazo do antivírus que ainda cabe no prazo do pedido.</summary>
    public static readonly TimeSpan PrazoMaximoDoAntivirus = PrazoDoPedidoDeVerificacao - ReservaDaLeituraEDoArmazenamento;

    public static void Configurar(WolverineOptions opcoes, VerificadorOptions verificador)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(verificador);

        // Mesmo contrato de códigos de enum e de instantes que a API aplica ao outro lado das filas.
        opcoes.UseSystemTextJsonForSerialization(OpcoesJsonDasMensagens.Configurar);

        RabbitMqTransportExpression transporte = ConectarAoRabbitMq(opcoes, verificador.RabbitMq);
        OuvirOsPedidos(opcoes, verificador.Paralelismo);
        DeclararAsFilasDeResultado(opcoes, transporte);
        opcoes.Policies.Add<PrazoDoPedido>();
        TentarDeNovoQuandoODependenteNaoResponde(opcoes);
    }

    private static RabbitMqTransportExpression ConectarAoRabbitMq(WolverineOptions opcoes, RabbitMqOptions rabbit) =>
        opcoes.UseRabbitMq(fabrica =>
        {
            if (!string.IsNullOrWhiteSpace(rabbit.Uri))
            {
                fabrica.Uri = new Uri(rabbit.Uri);
                return;
            }

            fabrica.HostName = rabbit.Host;
            fabrica.Port = rabbit.Port;
            fabrica.VirtualHost = rabbit.VirtualHost;
            fabrica.UserName = rabbit.Usuario;
            fabrica.Password = rabbit.Senha;
        })
        .AutoProvision();

    // No modo inline, a concorrência vem de um listener por slot de paralelismo, cada um com um pedido por vez.
    private static void OuvirOsPedidos(WolverineOptions opcoes, int paralelismo) =>
        opcoes.ListenToRabbitQueue(FilasDaVerificacao.Pedidos, fila => fila.QueueType = QueueType.quorum)
            .ProcessInline()
            .ListenerCount(paralelismo)
            .PreFetchCount(1);

    // O resultado vai para a fila do destino do pedido (VerificarArquivoHandler escolhe), e todas são declaradas aqui,
    // sem regra de publicação por tipo: uma regra por tipo entregaria o resultado a todas. Inline: o pedido só é
    // confirmado depois de o RabbitMQ confirmar a publicação do resultado.
    private static void DeclararAsFilasDeResultado(WolverineOptions opcoes, RabbitMqTransportExpression transporte)
    {
        foreach (DestinoDoResultado destino in Enum.GetValues<DestinoDoResultado>())
        {
            string nome = FilasDaVerificacao.ResultadosDe(destino);
            transporte.DeclareQueue(nome, fila => fila.QueueType = QueueType.quorum);
            opcoes.Transports.GetOrCreate<RabbitMqTransport>().Queues[nome].Mode = EndpointMode.Inline;
        }
    }

    // O erro permanente do clamd não passa por aqui: o verificador o converte em recusa.
    private static void TentarDeNovoQuandoODependenteNaoResponde(WolverineOptions opcoes) =>
        opcoes.OnException<ClamdIndisponivelException>()
            .Or<ArmazenamentoException>()
            .RetryWithCooldown(EsperasEntreTentativas)
            .Then.MoveToErrorQueue();
}
