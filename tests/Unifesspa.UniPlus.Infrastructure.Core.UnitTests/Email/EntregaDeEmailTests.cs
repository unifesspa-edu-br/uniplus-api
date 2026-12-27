namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using System.Text.Json;

using AwesomeAssertions;

using MailKit.Net.Smtp;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Observability;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Wolverine;

public sealed class EntregaDeEmailTests : IDisposable
{
    private const string Assunto = "Código de instalação 481516";
    private const string CorpoTexto = "Seu código de confirmação é 481516.";
    private const string CorpoHtml = "<p>Seu código de confirmação é <b>481516</b>.</p>";

    private readonly ITransporteDeEmail _transporte = Substitute.For<ITransporteDeEmail>();
    private readonly IRepositorioDosPedidosDeEmail _repositorio = Substitute.For<IRepositorioDosPedidosDeEmail>();
    private readonly IUniPlusEncryptionService _cifra = Substitute.For<IUniPlusEncryptionService>();
    private readonly LoggerDeCaptura _logger = new();
    private readonly RelogioFixo _relogio = new(new DateTimeOffset(2026, 11, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly MetricasDaFilaDeEmail _metricas;
    private readonly ColetorDeMedidas _coletor;

    public EntregaDeEmailTests()
    {
        _metricas = new MetricasDaFilaDeEmail(_relogio);
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>()).Returns(async c =>
        {
            await c.ArgAt<Func<Task>>(1)();
            await c.ArgAt<Func<Task>>(2)();
        });
        _coletor = new ColetorDeMedidas(_metricas.Medidor);
    }

    public void Dispose()
    {
        _coletor.Dispose();
        _metricas.Dispose();
    }

    [Fact(DisplayName = "O log do aceite pelo servidor traz a finalidade, sem endereço, assunto nem corpo")]
    public async Task Handle_Aceito_LogSemConteudoNemEmail()
    {
        EnviarEmail mensagem = NovaMensagem();

        await Handle(mensagem, new Envelope { Attempts = 1 }, CancellationToken.None);

        await _transporte.Received(1).EnviarAsync(mensagem, Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>());
        string log = _logger.Texto;
        (log.Contains("E-mail aceito pelo servidor de e-mail da universidade") && log.Contains("instalacao.codigo")
            && !log.Contains("c***@unifesspa.edu.br") && !log.Contains("helena@example.org")
            && !log.Contains("481516") && !log.Contains(Assunto) && !log.Contains(CorpoTexto))
            .Should().BeTrue("o log deve informar o aceite sem incluir conteúdo pessoal");
    }

    [Fact(DisplayName = "A falha do transporte sobe saneada para o Wolverine reenviar, sem o endereço na exceção nem no log")]
    public async Task Handle_FalhaDoTransporte_RelancaESemEmailNoLog()
    {
        EnviarEmail mensagem = NovaMensagem();
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("550 rejeitado para helena@example.org"));

        Func<Task> envio = () => Handle(mensagem, new Envelope { Attempts = 3 }, CancellationToken.None);

        FalhaNoEnvioDeEmailException falha = (await envio.Should().ThrowAsync<FalhaNoEnvioDeEmailException>()).Which;
        falha.InnerException.Should().BeNull();
        (!falha.ToString().Contains("helena@example.org") && falha.ToString().Contains(mensagem.MensagemId.ToString())
            && falha.ToString().Contains("Transitoria")).Should().BeTrue("a exceção deve identificar a falha sem incluir o destinatário");
        string log = _logger.Texto;
        (log.Contains("tentativa 3") && !log.Contains("c***@unifesspa.edu.br") && !log.Contains("helena@example.org") && !log.Contains("481516"))
            .Should().BeTrue("o log deve informar a tentativa sem incluir conteúdo pessoal");
    }

    [Fact(DisplayName = "Destinatário que não é e-mail é logado e recusado sem tentar o transporte")]
    public async Task Handle_DestinatarioInvalido_NaoTentaOTransporte()
    {
        EnviarEmail invalida = NovaMensagem() with { Destinatario = "não é e-mail" };

        Func<Task> envio = () => Handle(invalida, new Envelope(), CancellationToken.None);

        await envio.Should().ThrowAsync<DestinatarioInvalidoException>();
        (!_logger.Texto.Contains(invalida.Destinatario)).Should().BeTrue("o destinatário não deve aparecer no log");
        await _transporte.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    [Fact(DisplayName = "Rejeição 5xx do relay vai para mortas, saneada e sem o endereço, sem passar pelo retry")]
    public async Task Handle_Rejeicao5xx_LancaRecusaPermanenteSaneada()
    {
        EnviarEmail mensagem = NovaMensagem();
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new SmtpCommandException(
                SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, "550 helena@example.org inexistente"));

        Func<Task> envio = () => Handle(mensagem, new Envelope(), CancellationToken.None);

        EnvioDeEmailRecusadoException recusa = (await envio.Should().ThrowAsync<EnvioDeEmailRecusadoException>()).Which;
        recusa.InnerException.Should().BeNull();
        (!recusa.ToString().Contains("helena@example.org")).Should().BeTrue("o destinatário não deve aparecer na exceção");
        (_logger.Texto.Contains("instalacao.codigo") && _logger.Texto.Contains(mensagem.MensagemId.ToString())
            && !_logger.Texto.Contains("helena@example.org")).Should().BeTrue("o log deve identificar o pedido sem incluir o destinatário");
    }

    [Fact(DisplayName = "O aceite pelo servidor soma em aceitos e guarda o instante do último aceite")]
    public async Task Handle_Enviado_SomaEmEnviadosEGuardaOInstante()
    {
        await Handle(NovaMensagem(), new Envelope(), CancellationToken.None);

        _coletor.Soma("uniplus.email.aceitos").Should().Be(1);
        _coletor.Ultima("uniplus.email.ultimo_aceite").Should().Be(_relogio.GetUtcNow().ToUnixTimeSeconds());
        _coletor.Ultima("uniplus.email.ultima_falha").Should().Be(0, "nenhuma falha aconteceu");
    }

    [Fact(DisplayName = "A falha transitória soma em falhas por tipo e guarda o instante da última falha")]
    public async Task Handle_FalhaTransitoria_SomaEmFalhasTransitoria()
    {
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException());

        Func<Task> envio = () => Handle(NovaMensagem(), new Envelope(), CancellationToken.None);

        await envio.Should().ThrowAsync<FalhaNoEnvioDeEmailException>();
        _coletor.Soma("uniplus.email.falhas", "tipo", "transitoria").Should().Be(1);
        _coletor.Soma("uniplus.email.falhas", "tipo", "permanente").Should().Be(0);
        _coletor.Ultima("uniplus.email.ultima_falha").Should().Be(_relogio.GetUtcNow().ToUnixTimeSeconds());
        _coletor.Ultima("uniplus.email.ultimo_aceite").Should().Be(0, "nenhum aceite aconteceu");
    }

    [Fact(DisplayName = "A recusa permanente do relay soma em falhas como permanente")]
    public async Task Handle_Rejeicao5xx_SomaEmFalhasPermanente()
    {
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, "550"));

        Func<Task> envio = () => Handle(NovaMensagem(), new Envelope(), CancellationToken.None);

        await envio.Should().ThrowAsync<EnvioDeEmailRecusadoException>();
        _coletor.Soma("uniplus.email.falhas", "tipo", "permanente").Should().Be(1);
    }

    [Fact(DisplayName = "O atraso até o aceite entra no histograma em segundos, sem rótulo de destinatário, assunto ou finalidade")]
    public async Task Handle_Enviado_RegistraOAtrasoSemDadoPessoal()
    {
        Envelope envelope = new() { SentAt = _relogio.GetUtcNow().AddSeconds(-82) };

        await Handle(NovaMensagem(), envelope, CancellationToken.None);

        MedidaColhida atraso = _coletor.Registradas("uniplus.email.atraso").Should().ContainSingle().Which;
        atraso.Valor.Should().Be(82);
        atraso.Etiquetas.Should().BeEmpty("o atraso não pode carregar destinatário, assunto nem finalidade");
    }

    [Fact(DisplayName = "Atraso negativo, de relógios divergentes, é registrado como zero")]
    public async Task Handle_PublicacaoNoFuturo_RegistraAtrasoZero()
    {
        Envelope envelope = new() { SentAt = _relogio.GetUtcNow().AddSeconds(3) };

        await Handle(NovaMensagem(), envelope, CancellationToken.None);

        _coletor.Registradas("uniplus.email.atraso").Should().ContainSingle().Which.Valor.Should().Be(0);
    }

    // Prova só a classificação: o prazo vencido sai como falha transitória, a exceção que a política da chain reenvia.
    // A volta à fila com o Wolverine real é provada pelo teste do Host "Falha transitória do relay não perde a mensagem:
    // ela chega na nova tentativa" (EnvioDeEmailTests).
    [Fact(DisplayName = "Prazo vencido no relay é classificado como falha transitória, não como recusa permanente")]
    public async Task Handle_PrazoVencido_ClassificadoComoTransitorio()
    {
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new TimeoutException());

        Func<Task> envio = () => Handle(NovaMensagem(), new Envelope { Attempts = 1 }, CancellationToken.None);

        await envio.Should().ThrowAsync<FalhaNoEnvioDeEmailException>();
        _coletor.Soma("uniplus.email.falhas", "tipo", "transitoria").Should().Be(1);
        _coletor.Soma("uniplus.email.falhas", "tipo", "permanente").Should().Be(0, "prazo vencido não vai para as mortas");
        _coletor.Registradas("uniplus.email.atraso").Should().BeEmpty("nada foi aceito");
    }

    private Task<IReadOnlyList<DeliveryMessage<EntregarEmail>>> Handle(EnviarEmail email, Envelope envelope, CancellationToken ct)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(email);
        _repositorio.LerMetadadosAsync(email.MensagemId, ct).Returns(new MetadadosDoPedidoDeEmail(
            SituacaoDoPedidoDeEmail.Pendente, email.Finalidade, 0, null, _relogio.GetUtcNow()));
        _repositorio.ReservarAsync(email.MensagemId, email.Finalidade, Arg.Any<TimeSpan>(), ct).Returns((int?)1);
        _repositorio.RegistrarInicioDoEnvioAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(true);
        _repositorio.RegistrarAceiteAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        _repositorio.LiberarReservaAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        _repositorio.MarcarIncertoAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        _repositorio.MarcarFalhoAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        _repositorio.LerConteudoAsync(email.MensagemId, email.Finalidade, 1, ct).Returns(json);
        _cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(json);
        return Entrega().Handle(new EntregarEmail(email.MensagemId, email.Finalidade), envelope, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), ct).NaFilaComum();
    }

    private EntregaDeEmail Entrega() => new(_transporte, _repositorio, _cifra, _metricas, _relogio, _logger, Options.Create(new EmailEntregaOptions()));

    private static EnviarEmail NovaMensagem() => EnviarEmail.Para(
        Email.Criar("helena@example.org").Value!, Assunto, CorpoTexto, CorpoHtml, "instalacao.codigo");

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }

    private sealed class LoggerDeCaptura : ILogger<EntregaDeEmail>
    {
        private readonly List<string> _linhas = [];

        public string Texto => string.Join('\n', _linhas);

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);

            // A exceção também é lida: o que ela carrega iria para o sink do Serilog.
            _linhas.Add(formatter(state, exception) + exception);
        }
    }
}
