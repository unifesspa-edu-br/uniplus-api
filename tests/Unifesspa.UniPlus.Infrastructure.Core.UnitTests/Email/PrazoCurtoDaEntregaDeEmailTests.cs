namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

using Wolverine;

public sealed class PrazoCurtoDaEntregaDeEmailTests : IDisposable
{
    private static readonly TimeSpan Curto = TimeSpan.FromMinutes(15);
    private static readonly DateTimeOffset Agora = new(2027, 1, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly IRepositorioDosPedidosDeEmail _repositorio = Substitute.For<IRepositorioDosPedidosDeEmail>();
    private readonly ITransporteDeEmail _transporte = Substitute.For<ITransporteDeEmail>();
    private readonly IUniPlusEncryptionService _cifra = Substitute.For<IUniPlusEncryptionService>();
    private readonly MetricasDaFilaDeEmail _metricas = new(TimeProvider.System);
    private readonly EmailEntregaOptions _opcoes = new();

    public void Dispose() => _metricas.Dispose();

    [Fact]
    public async Task Handle_FinalidadeDePrazoCurto_ReservaPeloPrazoDela()
    {
        EntregarEmail mensagem = Pedido("teste.codigo");

        await Entregar(mensagem);

        await _repositorio.Received(1).ReservarAsync(mensagem.Referencia, mensagem.Finalidade, Curto, default);
    }

    [Fact]
    public async Task Handle_FinalidadeSemPrazoProprio_ReservaPeloPrazoGeral()
    {
        EntregarEmail mensagem = Pedido("teste.aviso");

        await Entregar(mensagem);

        await _repositorio.Received(1).ReservarAsync(mensagem.Referencia, mensagem.Finalidade, _opcoes.PrazoMaximoPendente, default);
    }

    [Theory]
    [InlineData("teste.codigo", false)]
    [InlineData("teste.aviso", true)]
    public async Task Handle_PedidoReservadoPorOutro_ReagendaNaFilaDaFinalidade(string finalidade, bool filaComum)
    {
        IReadOnlyList<object> saida = await Entregar(Pedido(finalidade));

        saida.Should().ContainSingle();
        (saida[0] is DeliveryMessage<EntregarEmail>).Should().Be(filaComum);
    }

    [Fact]
    public async Task Handle_PrazoCurtoVencido_NaoReagendaNemEnvia()
    {
        EntregarEmail mensagem = Pedido("teste.codigo");
        _repositorio.MarcarFalhoSeVencidoAsync(mensagem.Referencia, Agora - Curto, default).Returns(true);

        IReadOnlyList<object> saida = await Entregar(mensagem);

        saida.Should().BeEmpty();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Handle_PedidoAnteriorDePrazoCurto_ContinuaConsumido(int total)
    {
        EntregarEmail mensagem = Pedido("teste.codigo");
        await Entregar(mensagem, total);
        await _repositorio.Received(1).ReservarAsync(mensagem.Referencia, mensagem.Finalidade, Curto, default);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Handle_PrazoCurtoSemReserva_ReagendaNaFilaComum(int total)
    {
        IReadOnlyList<object> saida = await Entregar(Pedido("teste.codigo"), total);
        saida.Should().ContainSingle().Which.Should().BeAssignableTo<DeliveryMessage<EntregarEmail>>();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Partida_SemReserva_RegistraUmAviso(int total)
    {
        LoggerDeCaptura logger = new();
        ConferenciaDasFinalidadesDeEmailNaSubida conferencia = new(Catalogo(Curto), [], Options.Create(_opcoes), Options.Create(new EmailSmtpOptions { EnviosSimultaneos = total }), logger);
        await conferencia.StartAsync(default);
        logger.Niveis.Should().ContainSingle().Which.Should().Be(LogLevel.Warning);
    }

    [Fact]
    public async Task Handle_PrazoCurtoVencidoEntreAReservaEOInicio_NaoEnvia()
    {
        EntregarEmail mensagem = Pedido("teste.codigo");
        Reservado(mensagem);
        _repositorio.RegistrarInicioDoEnvioAsync(mensagem.Referencia, mensagem.Finalidade, 1, Curto, default).Returns(false);
        _repositorio.MarcarFalhoSeVencidoAsync(mensagem.Referencia, Agora - Curto, default).Returns(true);
        _transporte.EnviarAsync(default!, default!, default!, default).ReturnsForAnyArgs(static chamada => chamada.ArgAt<Func<Task>>(1)());

        IReadOnlyList<object> saida = await Entregar(mensagem);

        saida.Should().BeEmpty();
        await _repositorio.DidNotReceiveWithAnyArgs().RegistrarAceiteAsync(default, default!, default, default);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Catalogo_PrazoCurtoSemDuracao_Recusa(int segundos)
    {
        Action criar = () => _ = Catalogo(TimeSpan.FromSeconds(segundos));

        criar.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task Partida_PrazoCurtoAcimaDoGeral_Recusa()
    {
        CatalogoDeFinalidadesDeEmail catalogo = Catalogo(_opcoes.PrazoMaximoPendente.Add(TimeSpan.FromSeconds(1)));
        ConferenciaDasFinalidadesDeEmailNaSubida conferencia = new(catalogo, [], Options.Create(_opcoes), Options.Create(new EmailSmtpOptions()), NullLogger<ConferenciaDasFinalidadesDeEmailNaSubida>.Instance);

        Func<Task> iniciar = () => conferencia.StartAsync(CancellationToken.None);

        await iniciar.Should().ThrowAsync<InvalidOperationException>();
    }

    private static CatalogoDeFinalidadesDeEmail Catalogo(TimeSpan prazo) => new([new ModuloComPrazoCurto(prazo)]);

    private EntregarEmail Pedido(string finalidade)
    {
        EntregarEmail mensagem = new(Guid.NewGuid(), finalidade);
        _repositorio.LerMetadadosAsync(mensagem.Referencia, default)
            .Returns(new MetadadosDoPedidoDeEmail(SituacaoDoPedidoDeEmail.Pendente, finalidade, 0, null, Agora));
        return mensagem;
    }

    private void Reservado(EntregarEmail mensagem)
    {
        byte[] conteudo = JsonSerializer.SerializeToUtf8Bytes(new EnviarEmail(
            mensagem.Referencia, "helena@example.org", "Assunto", "Texto.", "<p>Texto.</p>", mensagem.Finalidade));
        _repositorio.ReservarAsync(mensagem.Referencia, mensagem.Finalidade, Curto, default).Returns((int?)1);
        _repositorio.LerConteudoAsync(mensagem.Referencia, mensagem.Finalidade, 1, Arg.Any<CancellationToken>()).Returns(conteudo);
        _cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(conteudo);
    }

    // Sem reserva concedida pelo repositório, a entrega reagenda o pedido sem ler o conteúdo.
    private Task<IReadOnlyList<object>> Entregar(EntregarEmail mensagem, int total = 5) =>
        new EntregaDeEmail(
            _transporte, _repositorio, _cifra, _metricas,
            new RelogioFixo(), NullLogger<EntregaDeEmail>.Instance, Options.Create(_opcoes))
        .Handle(mensagem, new Envelope(), Catalogo(Curto), Options.Create(new EmailSmtpOptions { EnviosSimultaneos = total }), new ControleDeEnviosDeEmail(Options.Create(new EmailSmtpOptions { EnviosSimultaneos = total })), default);

    private sealed class ModuloComPrazoCurto(TimeSpan prazo) : IFinalidadesDeEmailDoModulo
    {
        public string Modulo => "Teste";

        public IReadOnlyCollection<string> Finalidades { get; } = ["teste.codigo", "teste.aviso"];

        public IReadOnlyDictionary<string, TimeSpan> PrazosCurtos { get; } =
            new Dictionary<string, TimeSpan>(StringComparer.Ordinal) { ["teste.codigo"] = prazo };
    }

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private sealed class LoggerDeCaptura : ILogger<ConferenciaDasFinalidadesDeEmailNaSubida>
    {
        public List<LogLevel> Niveis { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Niveis.Add(logLevel);
    }
}
