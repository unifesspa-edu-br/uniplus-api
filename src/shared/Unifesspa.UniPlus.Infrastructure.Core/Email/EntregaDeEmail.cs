namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Logging;
using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

public sealed partial class EntregaDeEmail(
    ITransporteDeEmail transporte, IRepositorioDosPedidosDeEmail repositorio, IUniPlusEncryptionService cifra,
    MetricasDaFilaDeEmail metricas, TimeProvider relogio, ILogger<EntregaDeEmail> logger)
{
    internal static readonly TimeSpan[] EsperasEmLinha = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5)];
    internal static readonly TimeSpan[] EsperasDeReagendamento = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(30), TimeSpan.FromHours(1)];
    internal static int TentativasMaximasDaEntrega => 1 + EsperasEmLinha.Length + EsperasDeReagendamento.Length;

    public static void Configure(HandlerChain chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        chain.OnException<DestinatarioInvalidoException>().MoveToErrorQueue();
        chain.OnException<EnvioDeEmailRecusadoException>().MoveToErrorQueue();
        chain.OnException<Exception>().RetryWithCooldown(EsperasEmLinha)
            .Then.ScheduleRetry(EsperasDeReagendamento)
            .Then.MoveToErrorQueue();
    }

    [NonTransactional]
    public async Task Handle(EntregarEmail mensagem, Envelope envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(envelope);
        ValidarReferencia(mensagem);
        MetadadosDoPedidoDeEmail dados = await MetadadosAsync(mensagem, cancellationToken).ConfigureAwait(false);
        if (!await PrepararAsync(mensagem.Referencia, dados, cancellationToken).ConfigureAwait(false)) return;
        EnviarEmail email = await LerAsync(mensagem, envelope.Attempts, cancellationToken).ConfigureAwait(false);
        await ValidarDestinatarioAsync(email, cancellationToken).ConfigureAwait(false);
        await EnviarAsync(email, envelope, cancellationToken).ConfigureAwait(false);
    }

    private static void ValidarReferencia(EntregarEmail mensagem)
    {
        List<string> recusas = [];
        if (mensagem.Referencia == Guid.Empty) recusas.Add("Referência vazia.");
        if (!FinalidadesDeEmail.Reconhece(mensagem.Finalidade)) recusas.Add("Finalidade desconhecida.");
        if (recusas.Count > 0) throw new EnvioDeEmailRecusadoException(string.Join(" ", recusas));
    }

    private async Task<MetadadosDoPedidoDeEmail> MetadadosAsync(EntregarEmail mensagem, CancellationToken ct)
    {
        MetadadosDoPedidoDeEmail? dados = await repositorio.LerMetadadosAsync(mensagem.Referencia, ct).ConfigureAwait(false);
        if (dados is null || !string.Equals(dados.Finalidade, mensagem.Finalidade, StringComparison.Ordinal))
            throw new FalhaNoEnvioDeEmailException(mensagem.Referencia, "PedidoIndisponivel");
        return dados;
    }

    private async Task<bool> PrepararAsync(Guid id, MetadadosDoPedidoDeEmail dados, CancellationToken ct)
    {
        if (dados.Situacao != SituacaoDoPedidoDeEmail.Pendente) return false;
        if (dados.ReservadoAte is { } ate && ate <= relogio.GetUtcNow() && dados.Tentativas > 0)
        {
            await repositorio.MarcarIncertoSeReservaVencidaAsync(id, ct).ConfigureAwait(false);
        }
        return await repositorio.ReservarAsync(id, ct).ConfigureAwait(false);
    }

    private async Task<EnviarEmail> LerAsync(EntregarEmail mensagem, int tentativa, CancellationToken ct)
    {
        try
        {
            using CancellationTokenSource prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
            prazo.CancelAfter(RepositorioDosPedidosDeEmail.PrazoDeLeitura);
            return await DecifrarAsync(mensagem, prazo.Token).WaitAsync(prazo.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Exception falha = ex is OperationCanceledException && !ct.IsCancellationRequested ? new TimeoutException() : ex;
            await TratarFalhaDeLeituraAsync(mensagem.Referencia, tentativa, falha).ConfigureAwait(false);
            throw;
        }
    }

    private async Task TratarFalhaDeLeituraAsync(Guid id, int tentativa, Exception ex)
    {
        if (ex is VinculoDoPedidoDeEmailInvalidoException)
        {
            await repositorio.MarcarFalhoAsync(id, CancellationToken.None).ConfigureAwait(false);
            throw new EnvioDeEmailRecusadoException(id, "VinculoInvalido");
        }
        if (ex is not OperationCanceledException && tentativa >= TentativasMaximasDaEntrega)
            await repositorio.MarcarFalhoAsync(id, CancellationToken.None).ConfigureAwait(false);
        else
            await repositorio.LiberarReservaAsync(id, CancellationToken.None).ConfigureAwait(false);
        if (ex is not OperationCanceledException) throw new FalhaNoEnvioDeEmailException(id, "LeituraIndisponivel");
    }

    private async Task<EnviarEmail> DecifrarAsync(EntregarEmail mensagem, CancellationToken ct)
    {
        byte[]? conteudo = await repositorio.LerConteudoAsync(mensagem.Referencia, ct).ConfigureAwait(false);
        PedidoDeEmail pedido = new() { Id = mensagem.Referencia, Finalidade = mensagem.Finalidade, ConteudoCifrado = conteudo };
        return await pedido.LerConteudoAsync(cifra, ct).ConfigureAwait(false);
    }

    private async Task ValidarDestinatarioAsync(EnviarEmail email, CancellationToken ct)
    {
        if (EnderecoSmtp.EhAddrSpecComDominio(email.Destinatario) && Email.Criar(email.Destinatario).IsSuccess) return;
        await repositorio.MarcarFalhoAsync(email.MensagemId, ct).ConfigureAwait(false);
        throw new DestinatarioInvalidoException(email.MensagemId);
    }

    private async Task EnviarAsync(EnviarEmail email, Envelope envelope, CancellationToken ct)
    {
        bool iniciou = false;
        DateTimeOffset? aceite = null;
        bool relayAceitou = false;
        try
        {
            await transporte.EnviarAsync(email, async () => { await repositorio.RegistrarInicioDoEnvioAsync(email.MensagemId, ct).ConfigureAwait(false); iniciou = true; }, async () => { relayAceitou = true; aceite = await GravarAceiteAsync(email.MensagemId).ConfigureAwait(false); }, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (await TratarErroDeEnvioAsync(email, envelope.Attempts, ex, iniciou, relayAceitou, ct).ConfigureAwait(false)) throw;
            return;
        }
        RegistrarEnvio(email, envelope, aceite);
    }

    private async Task<bool> TratarErroDeEnvioAsync(EnviarEmail email, int tentativa, Exception ex, bool iniciou, bool relayAceitou, CancellationToken ct)
    {
        if (!relayAceitou) return await TratarInterrupcaoAsync(email, tentativa, ex, iniciou, ct).ConfigureAwait(false);
        metricas.RegistrarFalha(false, relogio.GetUtcNow());
        await RegistrarAceiteIncertoAsync(email, tentativa).ConfigureAwait(false);
        return false;
    }

    private async Task<bool> TratarInterrupcaoAsync(EnviarEmail email, int tentativa, Exception ex, bool iniciou, CancellationToken ct)
    {
        if (ex is OperationCanceledException && !iniciou)
        {
            await repositorio.LiberarReservaAsync(email.MensagemId, CancellationToken.None).ConfigureAwait(false);
            return true;
        }
        await TratarFalhaAsync(email, tentativa, ex, iniciou, ct).ConfigureAwait(false);
        return false;
    }

    private async Task<DateTimeOffset> GravarAceiteAsync(Guid id)
    {
        DateTimeOffset instante = relogio.GetUtcNow();
        await repositorio.RegistrarAceiteAsync(id, CancellationToken.None).ConfigureAwait(false);
        return instante;
    }

    private void RegistrarEnvio(EnviarEmail email, Envelope envelope, DateTimeOffset? aceite)
    {
        if (aceite is null) throw new FalhaNoEnvioDeEmailException(email.MensagemId, "AceiteNaoInformado");
        metricas.RegistrarEnvio(aceite.Value, aceite.Value - envelope.SentAt);
        LogEnviado(logger, email.Finalidade, email.MensagemId, envelope.Attempts);
    }

    private async Task TratarFalhaAsync(EnviarEmail email, int tentativa, Exception ex, bool iniciou, CancellationToken ct)
    {
        ResultadoDaFalhaDeEnvio classe = ClassificacaoDaFalhaDeEnvio.Classificar(ex, iniciou);
        metricas.RegistrarFalha(classe == ResultadoDaFalhaDeEnvio.Permanente, relogio.GetUtcNow());
        if (classe == ResultadoDaFalhaDeEnvio.AceiteIncerto)
        {
            await RegistrarAceiteIncertoAsync(email, tentativa).ConfigureAwait(false);
            return;
        }
        await TratarFalhaConfirmadaAsync(email, tentativa, classe, ct).ConfigureAwait(false);
    }

    private async Task RegistrarAceiteIncertoAsync(EnviarEmail email, int tentativa)
    {
        await repositorio.MarcarIncertoAsync(email.MensagemId, CancellationToken.None).ConfigureAwait(false);
        LogFalha(logger, email.Finalidade, email.MensagemId, tentativa, "AceiteIncerto");
    }

    private async Task TratarFalhaConfirmadaAsync(EnviarEmail email, int tentativa, ResultadoDaFalhaDeEnvio classe, CancellationToken ct)
    {
        if (classe == ResultadoDaFalhaDeEnvio.Permanente)
        {
            await repositorio.MarcarFalhoAsync(email.MensagemId, ct).ConfigureAwait(false);
            LogFalha(logger, email.Finalidade, email.MensagemId, tentativa, "Permanente");
            throw new EnvioDeEmailRecusadoException(email.MensagemId, "Permanente");
        }
        if (tentativa >= TentativasMaximasDaEntrega)
            await repositorio.MarcarFalhoAsync(email.MensagemId, ct).ConfigureAwait(false);
        else
            await repositorio.LiberarReservaAsync(email.MensagemId, ct).ConfigureAwait(false);
        LogFalha(logger, email.Finalidade, email.MensagemId, tentativa, "Transitoria");
        throw new FalhaNoEnvioDeEmailException(email.MensagemId, "Transitoria");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "E-mail enviado: finalidade {Finalidade}, mensagem {MensagemId}, tentativa {Tentativa}")]
    private static partial void LogEnviado(ILogger logger, string finalidade, Guid mensagemId, int tentativa);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falha ao enviar e-mail: finalidade {Finalidade}, mensagem {MensagemId}, tentativa {Tentativa}, categoria {Categoria}")]
    private static partial void LogFalha(ILogger logger, string finalidade, Guid mensagemId, int tentativa, string categoria);
}

/// <summary>O pedido de envio chegou com um destinatário que não é e-mail válido.</summary>
public sealed class DestinatarioInvalidoException : Exception
{
    public DestinatarioInvalidoException(Guid mensagemId)
        : base($"O destinatário do pedido de e-mail {mensagemId} não é um endereço válido.")
    {
    }

    public DestinatarioInvalidoException()
    {
    }

    public DestinatarioInvalidoException(string message)
        : base(message)
    {
    }

    public DestinatarioInvalidoException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// A entrega falhou. Carrega só o id do pedido e o tipo do erro original, para o endereço não
/// chegar ao log do Wolverine nem à tabela de mensagens mortas.
/// </summary>
public sealed class FalhaNoEnvioDeEmailException : Exception
{
    public FalhaNoEnvioDeEmailException(Guid mensagemId, string tipoDoErro)
        : base($"Falha ao enviar o pedido de e-mail {mensagemId} ({tipoDoErro}).")
    {
    }

    public FalhaNoEnvioDeEmailException()
    {
    }

    public FalhaNoEnvioDeEmailException(string message)
        : base(message)
    {
    }

    public FalhaNoEnvioDeEmailException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// O relay ou a montagem recusou o pedido de forma permanente; reenviar não resolve. Carrega só o
/// id e o tipo do erro, pelo mesmo motivo de <see cref="FalhaNoEnvioDeEmailException"/>.
/// </summary>
public sealed class EnvioDeEmailRecusadoException : Exception
{
    public EnvioDeEmailRecusadoException(Guid mensagemId, string tipoDoErro)
        : base($"Pedido de e-mail {mensagemId} recusado em definitivo ({tipoDoErro}).")
    {
    }

    public EnvioDeEmailRecusadoException()
    {
    }

    public EnvioDeEmailRecusadoException(string message)
        : base(message)
    {
    }

    public EnvioDeEmailRecusadoException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
