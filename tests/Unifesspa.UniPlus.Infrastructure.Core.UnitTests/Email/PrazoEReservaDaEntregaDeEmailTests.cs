namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

using Wolverine;

public sealed class PrazoEReservaDaEntregaDeEmailTests : IDisposable
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly IRepositorioDosPedidosDeEmail _repositorio = Substitute.For<IRepositorioDosPedidosDeEmail>();
    private readonly ITransporteDeEmail _transporte = Substitute.For<ITransporteDeEmail>();
    private readonly IUniPlusEncryptionService _cifra = Substitute.For<IUniPlusEncryptionService>();
    private readonly RelogioFixo _relogio = new();
    private readonly MetricasDaFilaDeEmail _metricas = new(new RelogioFixo());
    private readonly EntregarEmail _mensagem = new(Guid.NewGuid(), "instalacao.codigo");
    private readonly EmailEntregaOptions _opcoes = new();

    public void Dispose() => _metricas.Dispose();

    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, true)]
    public async Task Handle_ReservaNoLimiteOuVencida_ConfereVencimentoEstrito(int ticksAte, bool vencida)
    {
        ConfigurarMetadados(SituacaoDoPedidoDeEmail.Pendente, Agora, Agora.AddTicks(ticksAte));
        await EntregarAsync();
        await _repositorio.Received(vencida ? 1 : 0).MarcarIncertoSeReservaVencidaAsync(_mensagem.Referencia, default);
    }

    [Fact]
    public void LimiteDeExpiracaoDoPedido_PrazoInformado_SubtraiPrazoDoInstante()
    {
        TimeSpan prazo = TimeSpan.FromMinutes(37);
        LimitesDoPedidoDeEmail.LimiteDeExpiracaoDoPedido(Agora, prazo).Should().Be(Agora - prazo);
    }

    [Fact]
    public async Task Handle_ReservaOcupada_ReagendaDepoisDoVencimentoSemEnviar()
    {
        DateTimeOffset vencimento = Agora.AddMinutes(3);
        ConfigurarMetadados(SituacaoDoPedidoDeEmail.Pendente, Agora, vencimento);
        IReadOnlyList<DeliveryMessage<EntregarEmail>> saida = await EntregarAsync();
        saida.Count.Should().Be(1);
        (saida[0].Message == _mensagem).Should().BeTrue();
        (saida[0].Options.ScheduledTime == vencimento.AddSeconds(5)).Should().BeTrue();
        await _transporte.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Handle_ReentregaDePedidoAceito_EncerraSemEnviarOuReagendar()
    {
        ConfigurarMetadados(SituacaoDoPedidoDeEmail.Pendente, Agora, Agora.AddMinutes(1));
        IReadOnlyList<DeliveryMessage<EntregarEmail>> agendadas = await EntregarAsync();
        agendadas.Count.Should().Be(1);
        ConfigurarMetadados(SituacaoDoPedidoDeEmail.Aceito, Agora);
        IReadOnlyList<DeliveryMessage<EntregarEmail>> saida = await Entrega().Handle(agendadas[0].Message, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default).NaFilaComum();
        saida.Count.Should().Be(0);
        await _repositorio.Received(1).ReservarAsync(_mensagem.Referencia, _mensagem.Finalidade, _opcoes.PrazoMaximoPendente, default);
        await _transporte.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Handle_ReagendadoComNovaTentativa_LiberaReservaAposFalhaDeDecifra()
    {
        ConfigurarMetadados(SituacaoDoPedidoDeEmail.Pendente, Agora, Agora.AddMinutes(1));
        IReadOnlyList<DeliveryMessage<EntregarEmail>> agendadas = await Entrega().Handle(_mensagem, new Envelope { Attempts = EntregaDeEmail.TentativasMaximasDaEntrega }, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default).NaFilaComum();
        ConfigurarMetadados(SituacaoDoPedidoDeEmail.Pendente, Agora);
        ConfigurarEnvio();
        int reserva = EntregaDeEmail.TentativasMaximasDaEntrega;
        _repositorio.ReservarAsync(_mensagem.Referencia, _mensagem.Finalidade, _opcoes.PrazoMaximoPendente, default).Returns((int?)reserva);
        _repositorio.LiberarReservaAsync(_mensagem.Referencia, _mensagem.Finalidade, reserva, default).Returns(true);
        _cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns<Task<byte[]>>(_ => throw new InvalidOperationException());
        Func<Task> acao = () => Entrega().Handle(agendadas[0].Message, new Envelope { Attempts = 1 }, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        await acao.Should().ThrowAsync<FalhaNoEnvioDeEmailException>();
        await _repositorio.Received(1).LiberarReservaAsync(_mensagem.Referencia, _mensagem.Finalidade, reserva, default);
        await _repositorio.DidNotReceiveWithAnyArgs().MarcarFalhoAsync(default, default!, default, default);
    }

    [Fact]
    public async Task Handle_PedidoVencido_MarcaFalhoSemEnviar()
    {
        DateTimeOffset criado = Agora - _opcoes.PrazoMaximoPendente - TimeSpan.FromSeconds(1);
        ConfigurarMetadados(SituacaoDoPedidoDeEmail.Pendente, criado);
        bool falho = false;
        _repositorio.MarcarFalhoSeVencidoAsync(_mensagem.Referencia, Agora - _opcoes.PrazoMaximoPendente, default)
            .Returns(_ => { falho = true; return true; });
        IReadOnlyList<DeliveryMessage<EntregarEmail>> saida = await EntregarAsync();
        falho.Should().BeTrue();
        saida.Count.Should().Be(0);
        await _transporte.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Handle_PedidoDentroDoPrazo_ReservaEEnvia()
    {
        ConfigurarMetadados(SituacaoDoPedidoDeEmail.Pendente, Agora - _opcoes.PrazoMaximoPendente + TimeSpan.FromSeconds(1));
        ConfigurarEnvio();
        IReadOnlyList<DeliveryMessage<EntregarEmail>> saida = await EntregarAsync();
        saida.Count.Should().Be(0);
        await _repositorio.Received(1).ReservarAsync(_mensagem.Referencia, _mensagem.Finalidade, _opcoes.PrazoMaximoPendente, default);
        await _transporte.Received(1).EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), default);
    }

    [Fact]
    public async Task Handle_InicioRecusadoPorPrazo_MarcaFalhoSemEnviar()
    {
        ConfigurarMetadados(SituacaoDoPedidoDeEmail.Pendente, Agora);
        ConfigurarEnvio();
        _repositorio.RegistrarInicioDoEnvioAsync(_mensagem.Referencia, _mensagem.Finalidade, 1, _opcoes.PrazoMaximoPendente, default).Returns(false);
        _repositorio.MarcarFalhoSeVencidoAsync(_mensagem.Referencia, Agora - _opcoes.PrazoMaximoPendente, default).Returns(true);
        bool enviou = false;
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), default)
            .Returns(async chamada => { await chamada.ArgAt<Func<Task>>(1)(); enviou = true; });
        IReadOnlyList<DeliveryMessage<EntregarEmail>> saida = await EntregarAsync();
        saida.Should().BeEmpty();
        enviou.Should().BeFalse();
        await _repositorio.Received(1).MarcarFalhoSeVencidoAsync(_mensagem.Referencia, Agora - _opcoes.PrazoMaximoPendente, default);
    }

    [Fact]
    public async Task Handle_CancelamentoAntesDoInicio_LiberaReservaEReagenda()
    {
        ConfigurarMetadados(SituacaoDoPedidoDeEmail.Pendente, Agora);
        ConfigurarEnvio();
        using CancellationTokenSource parada = new();
        ConfigurarReservaComCancelamento(parada.Token);
        _repositorio.LiberarReservaAsync(_mensagem.Referencia, _mensagem.Finalidade, 1, CancellationToken.None).Returns(true);
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => { parada.Cancel(); throw new OperationCanceledException(parada.Token); });
        IReadOnlyList<DeliveryMessage<EntregarEmail>> saida = await Entrega().Handle(_mensagem, new Envelope { Attempts = EntregaDeEmail.TentativasMaximasDaEntrega }, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), parada.Token).NaFilaComum();
        saida.Should().ContainSingle();
        saida[0].Message.Should().Be(_mensagem);
        saida[0].Options.ScheduledTime.Should().Be(Agora.AddSeconds(5));
        await _repositorio.Received(1).LiberarReservaAsync(_mensagem.Referencia, _mensagem.Finalidade, 1, CancellationToken.None);
    }

    private void ConfigurarReservaComCancelamento(CancellationToken ct)
    {
        _repositorio.LerMetadadosAsync(_mensagem.Referencia, ct).Returns(new MetadadosDoPedidoDeEmail(SituacaoDoPedidoDeEmail.Pendente, _mensagem.Finalidade, 0, null, Agora));
        _repositorio.ReservarAsync(_mensagem.Referencia, _mensagem.Finalidade, _opcoes.PrazoMaximoPendente, ct).Returns((int?)1);
        _repositorio.LerConteudoAsync(_mensagem.Referencia, _mensagem.Finalidade, 1, Arg.Any<CancellationToken>()).Returns(JsonSerializer.SerializeToUtf8Bytes(
            new EnviarEmail(_mensagem.Referencia, "helena@example.org", "Aviso", "Texto", "<p>Texto</p>", _mensagem.Finalidade)));
    }

    private void ConfigurarMetadados(SituacaoDoPedidoDeEmail situacao, DateTimeOffset criado, DateTimeOffset? reservadoAte = null) =>
        _repositorio.LerMetadadosAsync(_mensagem.Referencia, default).Returns(new MetadadosDoPedidoDeEmail(situacao, _mensagem.Finalidade, 1, reservadoAte, criado));

    private void ConfigurarEnvio()
    {
        EnviarEmail email = new(_mensagem.Referencia, "helena@example.org", "Aviso", "Texto", "<p>Texto</p>", _mensagem.Finalidade);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(email);
        _repositorio.ReservarAsync(_mensagem.Referencia, _mensagem.Finalidade, _opcoes.PrazoMaximoPendente, default).Returns((int?)1);
        _repositorio.LerConteudoAsync(_mensagem.Referencia, _mensagem.Finalidade, 1, default).Returns(json);
        _cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(json);
        _repositorio.RegistrarInicioDoEnvioAsync(_mensagem.Referencia, _mensagem.Finalidade, 1, _opcoes.PrazoMaximoPendente, default).Returns(true);
        _repositorio.RegistrarAceiteAsync(_mensagem.Referencia, _mensagem.Finalidade, 1, default).Returns(true);
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), default)
            .Returns(async chamada => { await chamada.ArgAt<Func<Task>>(1)(); await chamada.ArgAt<Func<Task>>(2)(); });
    }

    private Task<IReadOnlyList<DeliveryMessage<EntregarEmail>>> EntregarAsync() => Entrega().Handle(_mensagem, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default).NaFilaComum();

    private EntregaDeEmail Entrega() => new(_transporte, _repositorio, _cifra, _metricas, _relogio,
        NullLogger<EntregaDeEmail>.Instance, Options.Create(_opcoes));

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }
}
