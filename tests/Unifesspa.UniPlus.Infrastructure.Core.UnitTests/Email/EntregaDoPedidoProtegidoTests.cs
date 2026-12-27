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

public sealed class EntregaDoPedidoProtegidoTests : IDisposable
{
    private readonly IRepositorioDosPedidosDeEmail _repositorio = Substitute.For<IRepositorioDosPedidosDeEmail>();
    private readonly IUniPlusEncryptionService _cifra = Substitute.For<IUniPlusEncryptionService>();
    private readonly ITransporteDeEmail _transporte = Substitute.For<ITransporteDeEmail>();
    private readonly MetricasDaFilaDeEmail _metricas = new(TimeProvider.System);
    private readonly EnviarEmail _email = new(Guid.NewGuid(), "pessoa@example.invalid", "Assunto", "Texto", "<p>Texto</p>", "instalacao.codigo");
    private EntregarEmail Mensagem => new(_email.MensagemId, _email.Finalidade);
    public void Dispose() => _metricas.Dispose();

    [Fact]
    public async Task Handle_ReferenciaEFinalidadeInvalidas_AcumulaRecusasAntesDaLeitura()
    {
        Func<Task> acao = () => Entrega().Handle(new EntregarEmail(Guid.Empty, "desconhecida"), new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        string erro = (await acao.Should().ThrowAsync<EnvioDeEmailRecusadoException>()).Which.Message;
        erro.Should().Be("Referência vazia. Finalidade desconhecida.");
        await _repositorio.DidNotReceiveWithAnyArgs().LerMetadadosAsync(default, default);
    }

    [Theory]
    [InlineData(SituacaoDoPedidoDeEmail.Aceito)]
    [InlineData(SituacaoDoPedidoDeEmail.AceiteIncerto)]
    public async Task Handle_PedidoConcluido_NaoLeConteudoNemEnvia(SituacaoDoPedidoDeEmail situacao)
    {
        Metadados(situacao);
        await Entrega().Handle(Mensagem, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        await _repositorio.DidNotReceiveWithAnyArgs().LerConteudoAsync(default, default!, default, default);
        await _transporte.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Handle_ReservaDeOutraExecucao_NaoEnvia()
    {
        Metadados();
        _repositorio.ReservarAsync(_email.MensagemId, _email.Finalidade, Arg.Any<TimeSpan>(), default).Returns((int?)null);
        await Entrega().Handle(Mensagem, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        await _repositorio.DidNotReceiveWithAnyArgs().LerConteudoAsync(default, default!, default, default);
    }

    [Fact]
    public async Task Handle_ReservaVencida_MarcaIncertoSemEnviar()
    {
        _repositorio.LerMetadadosAsync(_email.MensagemId, default).Returns(new MetadadosDoPedidoDeEmail(
            SituacaoDoPedidoDeEmail.Pendente, _email.Finalidade, 1, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow));
        await Entrega().Handle(Mensagem, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        await _repositorio.Received(1).MarcarIncertoSeReservaVencidaAsync(_email.MensagemId, default);
        await _repositorio.DidNotReceiveWithAnyArgs().LerConteudoAsync(default, default!, default, default);
    }

    [Fact]
    public async Task Handle_Aceite_GravaAntesDoRetornoDoTransporte()
    {
        Preparar();
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>()).Returns(async c =>
        {
            await c.ArgAt<Func<Task>>(1)();
            await c.ArgAt<Func<Task>>(2)();
            await _repositorio.Received(1).RegistrarAceiteAsync(_email.MensagemId, _email.Finalidade, 1, CancellationToken.None);
        });
        await Entrega().Handle(Mensagem, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Handle_FalhaAoGravarAceite_TentaNovamenteSemReenvio(int falhas)
    {
        Preparar();
        int tentativas = 0;
        _repositorio.RegistrarAceiteAsync(_email.MensagemId, _email.Finalidade, 1, CancellationToken.None)
            .Returns<Task<bool>>(_ => ++tentativas <= falhas ? throw new Npgsql.NpgsqlException("falha") : Task.FromResult(true));
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns(async c => { await c.ArgAt<Func<Task>>(1)(); await c.ArgAt<Func<Task>>(2)(); });
        await Entrega().Handle(Mensagem, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        await _repositorio.Received(falhas == 1 ? 2 : 3).RegistrarAceiteAsync(_email.MensagemId, _email.Finalidade, 1, CancellationToken.None);
        await _repositorio.Received(falhas == 3 ? 1 : 0).MarcarIncertoAsync(_email.MensagemId, _email.Finalidade, 1, CancellationToken.None);
        await _transporte.Received(1).EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>());
        await _repositorio.DidNotReceiveWithAnyArgs().LiberarReservaAsync(default, default!, default, default);
    }

    [Fact]
    public async Task Handle_FalhaAposInicio_MarcaIncertoEConclui()
    {
        Preparar();
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>()).Returns<Task>(async c =>
        {
            await c.ArgAt<Func<Task>>(1)();
            throw new TimeoutException("pessoa@example.invalid Texto");
        });
        await Entrega().Handle(Mensagem, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        await _repositorio.Received(1).MarcarIncertoAsync(_email.MensagemId, _email.Finalidade, 1, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_MetadadosAusentesOuDivergentes_FalhaSemConsultarConteudo(bool divergente)
    {
        if (divergente)
            _repositorio.LerMetadadosAsync(_email.MensagemId, default).Returns(new MetadadosDoPedidoDeEmail(
                SituacaoDoPedidoDeEmail.Pendente, "pedido.aprovado", 0, null, DateTimeOffset.UtcNow));
        Func<Task> acao = () => Entrega().Handle(Mensagem, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        if (divergente)
            (await acao.Should().ThrowAsync<EnvioDeEmailRecusadoException>()).Which.Message.Should().Contain("FinalidadeDivergente");
        else
            await acao.Should().ThrowAsync<FalhaNoEnvioDeEmailException>();
        await _repositorio.DidNotReceiveWithAnyArgs().LerConteudoAsync(default, default!, default, default);
    }

    [Fact]
    public async Task Handle_FinalidadeDivergenteNaUltimaTentativa_RecusaSemAlterarPedido()
    {
        _repositorio.LerMetadadosAsync(_email.MensagemId, default).Returns(new MetadadosDoPedidoDeEmail(
            SituacaoDoPedidoDeEmail.Pendente, "pedido.aprovado", 0, null, DateTimeOffset.UtcNow));
        Func<Task> acao = () => Entrega().Handle(Mensagem, new Envelope { Attempts = EntregaDeEmail.TentativasMaximasDaEntrega }, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        (await acao.Should().ThrowAsync<EnvioDeEmailRecusadoException>()).Which.Message.Should().Contain("FinalidadeDivergente");
        await _repositorio.DidNotReceiveWithAnyArgs().MarcarFalhoPendenteAsync(default, default);
        await _repositorio.DidNotReceiveWithAnyArgs().ReservarAsync(default, default!, default, default);
    }

    [Fact]
    public async Task Handle_CifraIndisponivel_LiberaReservaParaNovaTentativa()
    {
        Preparar();
        _cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns<Task<byte[]>>(_ => throw new InvalidOperationException("pessoa@example.invalid Texto"));
        Func<Task> acao = () => Entrega().Handle(Mensagem, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        string erro = (await acao.Should().ThrowAsync<FalhaNoEnvioDeEmailException>()).Which.ToString();
        erro.Should().NotContain("pessoa@example.invalid").And.NotContain("Texto");
        await _repositorio.Received(1).LiberarReservaAsync(_email.MensagemId, _email.Finalidade, 1, CancellationToken.None);
    }

    [Fact]
    public async Task Handle_FalhasAntesDaReservaEDecifraNaUltimaTentativa_MarcaFalho()
    {
        Preparar();
        bool falham = true;
        MetadadosDoPedidoDeEmail pendente = new(SituacaoDoPedidoDeEmail.Pendente, _email.Finalidade, 0, null, DateTimeOffset.UtcNow);
        _repositorio.LerMetadadosAsync(_email.MensagemId, default).Returns<Task<MetadadosDoPedidoDeEmail?>>(_ => falham ? throw new InvalidOperationException() : Task.FromResult<MetadadosDoPedidoDeEmail?>(pendente));
        await FalharAsTentativasAnterioresAsync();
        falham = false;
        _cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns<Task<byte[]>>(_ => throw new InvalidOperationException());
        Func<Task> ultima = () => Entrega().Handle(Mensagem, new Envelope { Attempts = EntregaDeEmail.TentativasMaximasDaEntrega }, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        await ultima.Should().ThrowAsync<FalhaNoEnvioDeEmailException>();
        await _repositorio.Received(1).MarcarFalhoAsync(_email.MensagemId, _email.Finalidade, 1, CancellationToken.None);
        await _repositorio.DidNotReceiveWithAnyArgs().LiberarReservaAsync(default, default!, default, default);
    }

    private async Task FalharAsTentativasAnterioresAsync()
    {
        for (int tentativa = 1; tentativa < EntregaDeEmail.TentativasMaximasDaEntrega; tentativa++)
        {
            Func<Task> acao = () => Entrega().Handle(Mensagem, new Envelope { Attempts = tentativa }, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
            await acao.Should().ThrowAsync<InvalidOperationException>();
        }
    }

    [Fact]
    public async Task Handle_FalhaAntesDaReservaNaUltimaTentativa_NaoMarcaOPedido()
    {
        _repositorio.LerMetadadosAsync(_email.MensagemId, default).Returns<Task<MetadadosDoPedidoDeEmail?>>(_ => throw new InvalidOperationException());
        Func<Task> acao = () => Entrega().Handle(Mensagem, new Envelope { Attempts = EntregaDeEmail.TentativasMaximasDaEntrega }, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        await acao.Should().ThrowAsync<InvalidOperationException>();
        await _repositorio.DidNotReceiveWithAnyArgs().MarcarFalhoPendenteAsync(default, default);
    }

    [Fact]
    public async Task Handle_FalhaTransitoriaDoTransporteNaUltimaTentativa_MarcaFalhoPelaPosse()
    {
        Preparar();
        _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException());
        Func<Task> acao = () => Entrega().Handle(Mensagem, new Envelope { Attempts = EntregaDeEmail.TentativasMaximasDaEntrega }, FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        await acao.Should().ThrowAsync<FalhaNoEnvioDeEmailException>();
        await _repositorio.Received(1).MarcarFalhoAsync(_email.MensagemId, _email.Finalidade, 1, default);
    }

    [Fact]
    public async Task Handle_ConteudoComOutroVinculo_MarcaFalho()
    {
        Preparar();
        byte[] trocado = JsonSerializer.SerializeToUtf8Bytes(_email with { MensagemId = Guid.NewGuid() });
        _cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(trocado);
        Func<Task> acao = () => Entrega().Handle(Mensagem, new Envelope(), FinalidadesDeEmailDeTeste.Catalogo, Options.Create(new EmailSmtpOptions()), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions())), default);
        await acao.Should().ThrowAsync<EnvioDeEmailRecusadoException>();
        await _repositorio.Received(1).MarcarFalhoAsync(_email.MensagemId, _email.Finalidade, 1, default);
    }

    private void Metadados(SituacaoDoPedidoDeEmail situacao = SituacaoDoPedidoDeEmail.Pendente) =>
        _repositorio.LerMetadadosAsync(_email.MensagemId, default).Returns(new MetadadosDoPedidoDeEmail(situacao, _email.Finalidade, 0, null, DateTimeOffset.UtcNow));

    private void Preparar()
    {
        Metadados();
        _repositorio.RegistrarInicioDoEnvioAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(true);
        _repositorio.RegistrarAceiteAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        _repositorio.LiberarReservaAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        _repositorio.MarcarIncertoAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        _repositorio.MarcarFalhoAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(_email);
        _repositorio.ReservarAsync(_email.MensagemId, _email.Finalidade, Arg.Any<TimeSpan>(), default).Returns((int?)1);
        _repositorio.LerConteudoAsync(_email.MensagemId, _email.Finalidade, 1, default).Returns(json);
        _cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(json);
    }

    private EntregaDeEmail Entrega() => new(_transporte, _repositorio, _cifra, _metricas, TimeProvider.System, NullLogger<EntregaDeEmail>.Instance, Options.Create(new EmailEntregaOptions()));
}
