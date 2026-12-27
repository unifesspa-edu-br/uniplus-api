namespace Unifesspa.UniPlus.Infrastructure.Core.Email;


using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Wolverine;
using Wolverine.Attributes;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

public sealed partial class EntregaDeEmail(
    ITransporteDeEmail transporte, IRepositorioDosPedidosDeEmail repositorio, IUniPlusEncryptionService cifra,
    MetricasDaFilaDeEmail metricas, TimeProvider relogio, ILogger<EntregaDeEmail> logger, IOptions<EmailEntregaOptions> opcoes)
{
    internal static readonly TimeSpan[] EsperasEmLinha = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5)];
    internal static readonly TimeSpan[] EsperasDeReagendamento = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(30), TimeSpan.FromHours(1)];
    private static readonly TimeSpan[] EsperasParaGravarAceite = [TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3)];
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
    public async Task<IReadOnlyList<object>> Handle(EntregarEmail mensagem, Envelope envelope, CatalogoDeFinalidadesDeEmail catalogo, IOptions<EmailSmtpOptions> smtp, ControleDeEnviosDeEmail controle, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(smtp);
        ArgumentNullException.ThrowIfNull(controle);
        ValidarReferencia(mensagem, catalogo);
        RegraDeEntrega regra = RegraDeEntrega.Da(catalogo, mensagem.Finalidade, opcoes.Value.PrazoMaximoPendente, smtp.Value.EnviosSimultaneos);
        await controle.AguardarAsync(cancellationToken).ConfigureAwait(false);
        try { return await EntregarAsync(mensagem, envelope, regra, cancellationToken).ConfigureAwait(false); }
        finally { controle.Liberar(); }
    }

    private async Task<IReadOnlyList<object>> EntregarAsync(EntregarEmail mensagem, Envelope envelope, RegraDeEntrega regra, CancellationToken cancellationToken)
    {
        (int? reserva, IReadOnlyList<object> saida) = await PrepararEntregaAsync(mensagem, regra, envelope.Attempts, cancellationToken).ConfigureAwait(false);
        if (reserva is null) return saida;
        return await EntregarReservadoAsync(new Execucao(mensagem, regra, envelope.Attempts, reserva.Value), envelope, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(int? Reserva, IReadOnlyList<object> Saida)> PrepararEntregaAsync(EntregarEmail mensagem, RegraDeEntrega regra, int tentativa, CancellationToken ct)
    {
        MetadadosDoPedidoDeEmail dados = await MetadadosAsync(mensagem, ct).ConfigureAwait(false);
        try
        {
            int? reserva = await PrepararAsync(mensagem, regra, dados, ct).ConfigureAwait(false);
            return reserva is null ? (null, await ReagendarAsync(mensagem, regra, ct).ConfigureAwait(false)) : (reserva, []);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or EnvioDeEmailRecusadoException) && Esgotou(tentativa))
        {
            await repositorio.MarcarFalhoPendenteAsync(mensagem.Referencia, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<IReadOnlyList<object>> ReagendarAsync(EntregarEmail mensagem, RegraDeEntrega regra, CancellationToken ct)
    {
        MetadadosDoPedidoDeEmail dados = await MetadadosAsync(mensagem, ct).ConfigureAwait(false);
        if (dados.Situacao != SituacaoDoPedidoDeEmail.Pendente) return [];
        DateTimeOffset limite = LimitesDoPedidoDeEmail.LimiteDeExpiracaoDoPedido(relogio.GetUtcNow(), regra.Prazo);
        if (await repositorio.MarcarFalhoSeVencidoAsync(mensagem.Referencia, limite, ct).ConfigureAwait(false)) return [];
        DateTimeOffset quando = dados.ReservadoAte ?? relogio.GetUtcNow();
        if (quando < relogio.GetUtcNow()) quando = relogio.GetUtcNow();
        return [regra.Agendar(mensagem, quando.AddSeconds(5))];
    }

    private async Task<IReadOnlyList<object>> EntregarReservadoAsync(Execucao execucao, Envelope envelope, CancellationToken cancellationToken)
    {
        try
        {
            EnviarEmail email = await LerAsync(execucao, cancellationToken).ConfigureAwait(false);
            await ValidarDestinatarioAsync(email, execucao, cancellationToken).ConfigureAwait(false);
            await EnviarAsync(email, envelope, execucao, cancellationToken).ConfigureAwait(false);
        }
        catch (PrazoVencidoException) { return []; }
        catch (PossePerdidaException) { return await TratarPossePerdidaAsync(execucao, envelope, cancellationToken).ConfigureAwait(false); }
        catch (OperationCanceledException) when (!execucao.Iniciou && cancellationToken.IsCancellationRequested)
        { return await RetomarAposCancelamentoAsync(execucao).ConfigureAwait(false); }
        return [];
    }

    private async Task<IReadOnlyList<object>> TratarPossePerdidaAsync(Execucao execucao, Envelope envelope, CancellationToken ct)
    {
        if (!execucao.Iniciou) return await AgendarRetomadaSeNaoCanceladoAsync(execucao, ct).ConfigureAwait(false);
        LogFalha(logger, execucao.Mensagem.Finalidade, execucao.Mensagem.Referencia, envelope.Attempts, "posse perdida");
        return [];
    }

    private async Task<IReadOnlyList<object>> AgendarRetomadaSeNaoCanceladoAsync(Execucao execucao, CancellationToken ct)
    {
        MetadadosDoPedidoDeEmail? dados = await repositorio.LerMetadadosAsync(execucao.Mensagem.Referencia, ct).ConfigureAwait(false);
        return dados?.Situacao == SituacaoDoPedidoDeEmail.Cancelado ? [] : AgendarRetomada(execucao);
    }

    private async Task<IReadOnlyList<object>> RetomarAposCancelamentoAsync(Execucao execucao)
    {
        await repositorio.LiberarReservaAsync(execucao.Mensagem.Referencia, execucao.Mensagem.Finalidade, execucao.Reserva, CancellationToken.None).ConfigureAwait(false);
        return AgendarRetomada(execucao);
    }

    private IReadOnlyList<object> AgendarRetomada(Execucao execucao) =>
        [execucao.Regra.Agendar(execucao.Mensagem, relogio.GetUtcNow().AddSeconds(5))];

    private static void ValidarReferencia(EntregarEmail mensagem, CatalogoDeFinalidadesDeEmail catalogo)
    {
        List<string> recusas = [];
        if (mensagem.Referencia == Guid.Empty) recusas.Add("Referência vazia.");
        if (!catalogo.Reconhece(mensagem.Finalidade)) recusas.Add("Finalidade desconhecida.");
        if (recusas.Count > 0) throw new EnvioDeEmailRecusadoException(string.Join(" ", recusas));
    }

    private async Task<MetadadosDoPedidoDeEmail> MetadadosAsync(EntregarEmail mensagem, CancellationToken ct)
    {
        MetadadosDoPedidoDeEmail? dados = await repositorio.LerMetadadosAsync(mensagem.Referencia, ct).ConfigureAwait(false);
        if (dados is null) throw new FalhaNoEnvioDeEmailException(mensagem.Referencia, "PedidoIndisponivel");
        if (!string.Equals(dados.Finalidade, mensagem.Finalidade, StringComparison.Ordinal))
            throw new EnvioDeEmailRecusadoException(mensagem.Referencia, "FinalidadeDivergente");
        return dados;
    }

    private async Task<int?> PrepararAsync(EntregarEmail mensagem, RegraDeEntrega regra, MetadadosDoPedidoDeEmail dados, CancellationToken ct)
    {
        if (dados.Situacao != SituacaoDoPedidoDeEmail.Pendente) return null;
        if (dados.ReservaVencida(relogio.GetUtcNow()) && dados.Tentativas > 0)
        {
            await repositorio.MarcarIncertoSeReservaVencidaAsync(mensagem.Referencia, ct).ConfigureAwait(false);
        }
        return await repositorio.ReservarAsync(mensagem.Referencia, mensagem.Finalidade, regra.Prazo, ct).ConfigureAwait(false);
    }

    private async Task<EnviarEmail> LerAsync(Execucao execucao, CancellationToken ct)
    {
        try
        {
            using CancellationTokenSource prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
            prazo.CancelAfter(RepositorioDosPedidosDeEmail.PrazoDeLeitura);
            return await DecifrarAsync(execucao, prazo.Token).WaitAsync(prazo.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (PossePerdidaException) { throw; }
        catch (Exception ex)
        {
            Exception falha = ex is OperationCanceledException && !ct.IsCancellationRequested ? new TimeoutException() : ex;
            await TratarFalhaDeLeituraAsync(execucao, falha).ConfigureAwait(false);
            throw;
        }
    }

    private async Task TratarFalhaDeLeituraAsync(Execucao execucao, Exception ex)
    {
        Guid id = execucao.Mensagem.Referencia;
        bool falho = ex is VinculoDoPedidoDeEmailInvalidoException ||
            (ex is not OperationCanceledException && Esgotou(execucao.TentativaEntrega));
        bool atualizado = falho
            ? await repositorio.MarcarFalhoAsync(id, execucao.Mensagem.Finalidade, execucao.Reserva, CancellationToken.None).ConfigureAwait(false)
            : await repositorio.LiberarReservaAsync(id, execucao.Mensagem.Finalidade, execucao.Reserva, CancellationToken.None).ConfigureAwait(false);
        ExigirPosse(atualizado);
        if (ex is VinculoDoPedidoDeEmailInvalidoException) throw new EnvioDeEmailRecusadoException(id, "VinculoInvalido");
        if (ex is not OperationCanceledException) throw new FalhaNoEnvioDeEmailException(id, "LeituraIndisponivel");
    }

    private async Task<EnviarEmail> DecifrarAsync(Execucao execucao, CancellationToken ct)
    {
        EntregarEmail mensagem = execucao.Mensagem;
        byte[]? conteudo = await repositorio.LerConteudoAsync(mensagem.Referencia, mensagem.Finalidade, execucao.Reserva, ct).ConfigureAwait(false);
        if (conteudo is null) throw new PossePerdidaException();
        PedidoDeEmail pedido = new() { Id = mensagem.Referencia, Finalidade = mensagem.Finalidade, ConteudoCifrado = conteudo };
        return await pedido.LerConteudoAsync(cifra, logger, ct).ConfigureAwait(false);
    }

    private async Task ValidarDestinatarioAsync(EnviarEmail email, Execucao execucao, CancellationToken ct)
    {
        if (EnderecoSmtp.EhAddrSpecComDominio(email.Destinatario) && Email.Criar(email.Destinatario).IsSuccess) return;
        ExigirPosse(await repositorio.MarcarFalhoAsync(email.MensagemId, execucao.Mensagem.Finalidade, execucao.Reserva, ct).ConfigureAwait(false));
        throw new DestinatarioInvalidoException(email.MensagemId);
    }

    private async Task EnviarAsync(EnviarEmail email, Envelope envelope, Execucao execucao, CancellationToken ct)
    {
        try
        {
            await transporte.EnviarAsync(email, () => IniciarAsync(execucao, ct), () => AceitarAsync(execucao), ct).ConfigureAwait(false);
        }
        catch (PossePerdidaException) { throw; }
        catch (PrazoVencidoException) { throw; }
        catch (OperationCanceledException) when (!execucao.Iniciou && ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            if (await TratarErroDeEnvioAsync(email, execucao, ex, execucao.RelayAceitou, ct).ConfigureAwait(false)) throw;
            return;
        }
        RegistrarAceite(email, envelope, execucao.Aceite);
    }

    private async Task IniciarAsync(Execucao execucao, CancellationToken ct)
    {
        bool iniciou = await repositorio.RegistrarInicioDoEnvioAsync(execucao.Mensagem.Referencia, execucao.Mensagem.Finalidade, execucao.Reserva, execucao.Regra.Prazo, ct).ConfigureAwait(false);
        if (!iniciou)
        {
            DateTimeOffset limite = LimitesDoPedidoDeEmail.LimiteDeExpiracaoDoPedido(relogio.GetUtcNow(), execucao.Regra.Prazo);
            if (await repositorio.MarcarFalhoSeVencidoAsync(execucao.Mensagem.Referencia, limite, ct).ConfigureAwait(false)) throw new PrazoVencidoException();
            throw new PossePerdidaException();
        }
        execucao.Iniciou = true;
    }

    private async Task<bool> TratarErroDeEnvioAsync(EnviarEmail email, Execucao execucao, Exception ex, bool relayAceitou, CancellationToken ct)
    {
        if (!relayAceitou) return await TratarInterrupcaoAsync(email, execucao, ex, ct).ConfigureAwait(false);
        metricas.RegistrarFalha(false, relogio.GetUtcNow());
        await RegistrarAceiteIncertoAsync(email, execucao).ConfigureAwait(false);
        return false;
    }

    private async Task<bool> TratarInterrupcaoAsync(EnviarEmail email, Execucao execucao, Exception ex, CancellationToken ct)
    {
        if (ex is OperationCanceledException && !execucao.Iniciou)
        {
            ExigirPosse(await repositorio.LiberarReservaAsync(email.MensagemId, execucao.Mensagem.Finalidade, execucao.Reserva, CancellationToken.None).ConfigureAwait(false));
            return true;
        }
        await TratarFalhaAsync(email, execucao, ex, ct).ConfigureAwait(false);
        return false;
    }

    private async Task AceitarAsync(Execucao execucao)
    {
        execucao.RelayAceitou = true;
        DateTimeOffset instante = relogio.GetUtcNow();
        ExigirPosse(await GravarAceiteAsync(execucao).ConfigureAwait(false));
        execucao.Aceite = instante;
    }

    private async Task<bool> GravarAceiteAsync(Execucao execucao)
    {
        for (int tentativa = 0; tentativa < EsperasParaGravarAceite.Length - 1; tentativa++)
        {
            await Task.Delay(EsperasParaGravarAceite[tentativa]).ConfigureAwait(false);
            try { return await repositorio.RegistrarAceiteAsync(execucao.Mensagem.Referencia, execucao.Mensagem.Finalidade, execucao.Reserva, CancellationToken.None).ConfigureAwait(false); }
            catch (Exception ex) when (FalhasEsperadasDoBancoDoPedidoDeEmail.Eh(ex))
            {
                LogGravacaoDoAceiteFalhou(logger, execucao.Mensagem.Referencia, tentativa + 1, ex.GetType().Name);
            }
        }
        await Task.Delay(EsperasParaGravarAceite[^1]).ConfigureAwait(false);
        return await repositorio.RegistrarAceiteAsync(execucao.Mensagem.Referencia, execucao.Mensagem.Finalidade, execucao.Reserva, CancellationToken.None).ConfigureAwait(false);
    }

    private void RegistrarAceite(EnviarEmail email, Envelope envelope, DateTimeOffset? aceite)
    {
        if (aceite is null) throw new FalhaNoEnvioDeEmailException(email.MensagemId, "AceiteNaoInformado");
        metricas.RegistrarEnvio(aceite.Value, aceite.Value - envelope.SentAt);
        LogAceite(logger, email.Finalidade, email.MensagemId, envelope.Attempts);
    }

    private async Task TratarFalhaAsync(EnviarEmail email, Execucao execucao, Exception ex, CancellationToken ct)
    {
        ResultadoDaFalhaDeEnvio classe = ClassificacaoDaFalhaDeEnvio.Classificar(ex, execucao.Iniciou);
        metricas.RegistrarFalha(classe == ResultadoDaFalhaDeEnvio.Permanente, relogio.GetUtcNow());
        if (classe == ResultadoDaFalhaDeEnvio.AceiteIncerto)
        {
            await RegistrarAceiteIncertoAsync(email, execucao).ConfigureAwait(false);
            return;
        }
        await TratarFalhaConfirmadaAsync(email, execucao, classe, ct).ConfigureAwait(false);
    }

    private async Task RegistrarAceiteIncertoAsync(EnviarEmail email, Execucao execucao)
    {
        ExigirPosse(await repositorio.MarcarIncertoAsync(email.MensagemId, execucao.Mensagem.Finalidade, execucao.Reserva, CancellationToken.None).ConfigureAwait(false));
        LogFalha(logger, email.Finalidade, email.MensagemId, execucao.TentativaEntrega, "AceiteIncerto");
    }

    private async Task TratarFalhaConfirmadaAsync(EnviarEmail email, Execucao execucao, ResultadoDaFalhaDeEnvio classe, CancellationToken ct)
    {
        bool permanente = classe == ResultadoDaFalhaDeEnvio.Permanente;
        bool falho = permanente || Esgotou(execucao.TentativaEntrega);
        bool atualizado = falho
            ? await repositorio.MarcarFalhoAsync(email.MensagemId, execucao.Mensagem.Finalidade, execucao.Reserva, ct).ConfigureAwait(false)
            : await repositorio.LiberarReservaAsync(email.MensagemId, execucao.Mensagem.Finalidade, execucao.Reserva, ct).ConfigureAwait(false);
        ExigirPosse(atualizado);
        string categoria = permanente ? "Permanente" : "Transitoria";
        LogFalha(logger, email.Finalidade, email.MensagemId, execucao.TentativaEntrega, categoria);
        if (permanente) throw new EnvioDeEmailRecusadoException(email.MensagemId, categoria);
        throw new FalhaNoEnvioDeEmailException(email.MensagemId, categoria);
    }

    private static bool Esgotou(int tentativa) => tentativa >= TentativasMaximasDaEntrega;

    private static void ExigirPosse(bool atualizou)
    {
        if (!atualizou) throw new PossePerdidaException();
    }

    private sealed class PossePerdidaException : Exception;
    private sealed class PrazoVencidoException : Exception;

    private sealed class Execucao(EntregarEmail mensagem, RegraDeEntrega regra, int tentativaEntrega, int reserva)
    {
        public EntregarEmail Mensagem { get; } = mensagem;
        public RegraDeEntrega Regra { get; } = regra;
        public int TentativaEntrega { get; } = tentativaEntrega;
        public int Reserva { get; } = reserva;
        public bool Iniciou { get; set; }
        public bool RelayAceitou { get; set; }
        public DateTimeOffset? Aceite { get; set; }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "E-mail aceito pelo servidor de e-mail da universidade: finalidade {Finalidade}, mensagem {MensagemId}, tentativa {Tentativa}")]
    private static partial void LogAceite(ILogger logger, string finalidade, Guid mensagemId, int tentativa);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gravação do aceite do e-mail falhou e será repetida sem reenviar: mensagem {MensagemId}, tentativa {Tentativa}, tipo do erro {TipoDoErro}")]
    private static partial void LogGravacaoDoAceiteFalhou(ILogger logger, Guid mensagemId, int tentativa, string tipoDoErro);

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
