namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

using Wolverine;

public sealed class PosseDaReservaDoPedidoDeEmailTests : IDisposable
{
    private readonly IRepositorioDosPedidosDeEmail _repositorio = Substitute.For<IRepositorioDosPedidosDeEmail>();
    private readonly IUniPlusEncryptionService _cifra = Substitute.For<IUniPlusEncryptionService>();
    private readonly ITransporteDeEmail _transporte = Substitute.For<ITransporteDeEmail>();
    private readonly ILogger<EntregaDeEmail> _logger = Substitute.For<ILogger<EntregaDeEmail>>();
    private readonly MetricasDaFilaDeEmail _metricas = new(TimeProvider.System);
    private readonly EnviarEmail _email = new(Guid.NewGuid(), "helena@example.org", "Aviso", "Texto", "<p>Texto</p>", "instalacao.codigo");

    public void Dispose() => _metricas.Dispose();

    [Fact]
    public async Task Handle_ConteudoSemPosseNaUltimaTentativa_ReagendaSemMarcarFalhoOuEnviar()
    {
        Preparar();
        _repositorio.LerConteudoAsync(_email.MensagemId, _email.Finalidade, 1, Arg.Any<CancellationToken>()).Returns((byte[]?)null);
        DateTimeOffset antes = DateTimeOffset.UtcNow;
        EntregarEmail mensagem = new(_email.MensagemId, _email.Finalidade);
        EntregaDeEmail entrega = new(_transporte, _repositorio, _cifra, _metricas, TimeProvider.System, _logger, Options.Create(new EmailEntregaOptions()));
        IReadOnlyList<DeliveryMessage<EntregarEmail>> saida = await entrega.Handle(mensagem, new Envelope { Attempts = EntregaDeEmail.TentativasMaximasDaEntrega }, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default).NaFilaComum();
        saida.Should().ContainSingle();
        saida[0].Message.Should().Be(mensagem);
        saida[0].Options.ScheduledTime.Should().BeOnOrAfter(antes.AddSeconds(5)).And.BeOnOrBefore(DateTimeOffset.UtcNow.AddSeconds(5));
        await _repositorio.DidNotReceiveWithAnyArgs().MarcarFalhoAsync(default, default!, default, default);
        await _repositorio.DidNotReceiveWithAnyArgs().MarcarFalhoPendenteAsync(default, default);
        await _transporte.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Handle_PossePerdidaAntesDoInicio_ReagendaENaoEnvia()
    {
        Preparar();
        bool enviou = false;
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns(async chamada => { await chamada.ArgAt<Func<Task>>(1)(); enviou = true; });
        DateTimeOffset antes = DateTimeOffset.UtcNow;
        IReadOnlyList<DeliveryMessage<EntregarEmail>> saida = await EntregarAsync();
        saida.Should().ContainSingle();
        saida[0].Message.Should().Be(new EntregarEmail(_email.MensagemId, _email.Finalidade));
        saida[0].Options.ScheduledTime.Should().BeOnOrAfter(antes.AddSeconds(5));
        saida[0].Options.ScheduledTime.Should().BeOnOrBefore(DateTimeOffset.UtcNow.AddSeconds(5));
        enviou.Should().BeFalse();
        await _repositorio.DidNotReceiveWithAnyArgs().RegistrarAceiteAsync(default, default!, default, default);
        await _repositorio.DidNotReceiveWithAnyArgs().LiberarReservaAsync(default, default!, default, default);
    }

    [Fact]
    public async Task Handle_PedidoCanceladoAntesDoInicio_EncerraSemReagendarNemEnviar()
    {
        Preparar();
        _repositorio.LerMetadadosAsync(_email.MensagemId, default).Returns(
            new MetadadosDoPedidoDeEmail(SituacaoDoPedidoDeEmail.Pendente, _email.Finalidade, 0, null, DateTimeOffset.UtcNow),
            new MetadadosDoPedidoDeEmail(SituacaoDoPedidoDeEmail.Cancelado, _email.Finalidade, 1, null, DateTimeOffset.UtcNow));
        bool enviou = false;
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns(async chamada => { await chamada.ArgAt<Func<Task>>(1)(); enviou = true; });

        IReadOnlyList<DeliveryMessage<EntregarEmail>> saida = await EntregarAsync();

        saida.Should().BeEmpty();
        enviou.Should().BeFalse();
        await _repositorio.DidNotReceive().MarcarFalhoAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        await _repositorio.DidNotReceive().LiberarReservaAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AceiteDeOutraTentativa_NaoSobrescreveERegistraPossePerdida()
    {
        Preparar();
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
        _repositorio.RegistrarInicioDoEnvioAsync(_email.MensagemId, _email.Finalidade, 1, Arg.Any<TimeSpan>(), default).Returns(true);
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns(async chamada => { await chamada.ArgAt<Func<Task>>(1)(); await chamada.ArgAt<Func<Task>>(2)(); });
        IReadOnlyList<DeliveryMessage<EntregarEmail>> saida = await EntregarAsync();
        saida.Should().BeEmpty();
        await _repositorio.Received(1).RegistrarAceiteAsync(_email.MensagemId, _email.Finalidade, 1, CancellationToken.None);
        await _repositorio.DidNotReceiveWithAnyArgs().MarcarIncertoAsync(default, default!, default, default);
        await _repositorio.DidNotReceiveWithAnyArgs().LiberarReservaAsync(default, default!, default, default);
        await _repositorio.DidNotReceiveWithAnyArgs().MarcarFalhoAsync(default, default!, default, default);
        VerificarLogDePossePerdida();
    }

    private void VerificarLogDePossePerdida() =>
        _logger.Received().Log(LogLevel.Warning, Arg.Any<EventId>(), Arg.Is<object>(x =>
            x.ToString()!.Contains("posse perdida", StringComparison.Ordinal) &&
            x.ToString()!.Contains(_email.MensagemId.ToString(), StringComparison.Ordinal) &&
            x.ToString()!.Contains(_email.Finalidade, StringComparison.Ordinal)), null, Arg.Any<Func<object, Exception?, string>>());

    [Fact]
    public async Task Handle_FalhaDaExecucaoAtrasada_NaoLiberaReservaNova()
    {
        Preparar();
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new TimeoutException());
        await EntregarAsync();
        await _repositorio.Received(1).LiberarReservaAsync(_email.MensagemId, _email.Finalidade, 1, default);
        await _repositorio.DidNotReceive().LiberarReservaAsync(_email.MensagemId, _email.Finalidade, 2, default);
    }

    private void Preparar()
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(_email);
        _repositorio.LerMetadadosAsync(_email.MensagemId, default).Returns(new MetadadosDoPedidoDeEmail(
            SituacaoDoPedidoDeEmail.Pendente, _email.Finalidade, 0, null, DateTimeOffset.UtcNow));
        _repositorio.ReservarAsync(_email.MensagemId, _email.Finalidade, Arg.Any<TimeSpan>(), default).Returns((int?)1);
        _repositorio.LerConteudoAsync(_email.MensagemId, _email.Finalidade, 1, Arg.Any<CancellationToken>()).Returns(json);
        _cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(json);
    }

    private Task<IReadOnlyList<DeliveryMessage<EntregarEmail>>> EntregarAsync() => new EntregaDeEmail(_transporte, _repositorio, _cifra, _metricas, TimeProvider.System, _logger, Options.Create(new EmailEntregaOptions()))
        .Handle(new EntregarEmail(_email.MensagemId, _email.Finalidade), new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default).NaFilaComum();
}
