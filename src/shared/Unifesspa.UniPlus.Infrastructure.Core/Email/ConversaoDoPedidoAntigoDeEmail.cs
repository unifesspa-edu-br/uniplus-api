namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Email;

using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

public sealed partial class ConversaoDoPedidoAntigoDeEmail(
    IRegistroDePedidosDeEmail registro, IRegistroDeAceiteIncertoDeEmail incertos,
    ILogger<ConversaoDoPedidoAntigoDeEmail> logger)
{
    public static void Configure(HandlerChain chain)
    {
        chain.OnException<FinalidadeDeEmailDesconhecidaException>().CustomAction(
            (runtime, ciclo, _) => ConcluirFalha(runtime, ciclo, "FinalidadeDesconhecida"), "Discard finalidade desconhecida");
        chain.OnException<Exception>().RetryWithCooldown(EntregaDeEmail.EsperasEmLinha).Then.CustomAction(
            (runtime, ciclo, _) => ConcluirFalha(runtime, ciclo, "ConversaoEsgotada"), "Discard conversão esgotada");
    }

    public Task<IReadOnlyList<EntregarEmail>> Handle(PedidoDeEmailDoFormatoAntigo mensagem, Envelope entrega, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(entrega);
        return ConverterAsync(mensagem.ParaEnviarEmail(), TentativaLidaPelaConversao.Obter(entrega), ct);
    }

    internal static async ValueTask ConcluirFalha(IWolverineRuntime runtime, IEnvelopeLifecycle ciclo, string categoria)
    {
        IServiceProvider services = runtime.Services;
        services.GetRequiredService<MetricasDaFilaDeEmail>().RegistrarFalha(true, services.GetRequiredService<TimeProvider>().GetUtcNow());
        Guid id = ciclo.Envelope?.Message is PedidoDeEmailDoFormatoAntigo pedido ? pedido.MensagemId : ciclo.Envelope?.Id ?? Guid.Empty;
        LogFalha(services.GetRequiredService<ILogger<ConversaoDoPedidoAntigoDeEmail>>(), id, categoria);
        await ciclo.CompleteAsync().ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<EntregarEmail>> ConverterAsync(EnviarEmail mensagem, int tentativa, CancellationToken ct)
    {
        // A decisão usa a tentativa deixada pela versão anterior, lida na primeira execução.
        if (DestinoDoPedidoAntigo.Decidir(tentativa) == DestinoDoPedidoDeEmailAntigo.AceiteIncerto)
        {
            bool novo = await incertos.RegistrarComAceiteIncertoAsync(mensagem, ct).ConfigureAwait(false);
            if (novo) LogIncerto(logger, mensagem.MensagemId, tentativa, "AceiteIncertoNaConversao");
            else LogExistente(logger, mensagem.MensagemId, "PedidoJaRegistrado");
            return [];
        }
        IReadOnlyList<EntregarEmail> saida = await registro.RegistrarAsync([mensagem], ct).ConfigureAwait(false);
        if (saida.Count == 0) LogExistente(logger, mensagem.MensagemId, "PedidoJaRegistrado");
        return saida;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Conversão de e-mail falhou: mensagem {MensagemId}, categoria {Categoria}")]
    private static partial void LogFalha(ILogger logger, Guid mensagemId, string categoria);
    [LoggerMessage(Level = LogLevel.Warning, Message = "Aceite incerto: mensagem {MensagemId}, tentativa {Tentativa}, categoria {Categoria}")]
    private static partial void LogIncerto(ILogger logger, Guid mensagemId, int tentativa, string categoria);
    [LoggerMessage(Level = LogLevel.Information, Message = "Pedido já registrado: mensagem {MensagemId}, categoria {Categoria}")]
    private static partial void LogExistente(ILogger logger, Guid mensagemId, string categoria);
}
