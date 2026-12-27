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

public sealed class ControleDeEnviosDeEmailTests
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(10);

    [Theory(DisplayName = "Entregas ao mesmo tempo não passam do total de envios simultâneos configurado")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Handle_EntregasSimultaneasDasDuasFilas_RespeitaOTotal(int total)
    {
        using Cenario cenario = new(total);
        Task[] entregas = Enumerable.Range(0, total + 2).Select(_ => cenario.EntregarAsync()).ToArray();
        cenario.EmTransporte.Should().Be(total);
        cenario.Liberar();
        await Task.WhenAll(entregas).WaitAsync(Limite);
        cenario.MaximoEmTransporte.Should().Be(total);
        cenario.Entradas.Should().Be(total + 2);
        cenario.Falhas.Should().Be(total + 2);
    }

    [Fact(DisplayName = "A entrega cancelada na espera não lê o pedido nem ocupa lugar")]
    public async Task Handle_CancelamentoDuranteAEspera_NaoLePedidoNemOcupaLugar()
    {
        using Cenario cenario = new(1);
        using CancellationTokenSource cancelamento = new();
        Task primeira = cenario.EntregarAsync();
        Task cancelada = cenario.EntregarAsync(cancelamento.Token);
        cancelamento.Cancel();
        await ((Func<Task>)(() => cancelada.WaitAsync(Limite))).Should().ThrowAsync<OperationCanceledException>();
        cenario.Leituras.Should().Be(1);
        Task seguinte = cenario.EntregarAsync();
        cenario.Liberar();
        await Task.WhenAll(primeira, seguinte).WaitAsync(Limite);
        cenario.Entradas.Should().Be(2);
        cenario.MaximoEmTransporte.Should().Be(1);
        cenario.Falhas.Should().Be(2);
    }

    private sealed class Cenario : IDisposable
    {
        private readonly IRepositorioDosPedidosDeEmail _repositorio = Substitute.For<IRepositorioDosPedidosDeEmail>();
        private readonly IUniPlusEncryptionService _cifra = Substitute.For<IUniPlusEncryptionService>();
        private readonly ITransporteDeEmail _transporte = Substitute.For<ITransporteDeEmail>();
        private readonly TaskCompletionSource _liberacao = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly MetricasDaFilaDeEmail _metricas = new(TimeProvider.System);
        private readonly EmailSmtpOptions _opcoes;
        private readonly ControleDeEnviosDeEmail _controle;
        private readonly EnviarEmail _email = new(Guid.NewGuid(), "teste@example.org", "Aviso", "Texto", "<p>Texto</p>", "instalacao.codigo");
        private int _emTransporte;
        private int _maximo;
        private int _entradas;
        private int _leituras;
        private int _falhas;

        public Cenario(int total)
        {
            _opcoes = new EmailSmtpOptions { EnviosSimultaneos = total };
            _controle = new ControleDeEnviosDeEmail(Options.Create(_opcoes));
            PrepararRepositorio();
            _transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
                .Returns(_ => EnviarAsync());
        }

        public int EmTransporte => Volatile.Read(ref _emTransporte);
        public int MaximoEmTransporte => Volatile.Read(ref _maximo);
        public int Entradas => Volatile.Read(ref _entradas);
        public int Leituras => Volatile.Read(ref _leituras);
        public int Falhas => Volatile.Read(ref _falhas);

        public async Task EntregarAsync(CancellationToken ct = default)
        {
            EntregaDeEmail entrega = new(_transporte, _repositorio, _cifra, _metricas, TimeProvider.System,
                NullLogger<EntregaDeEmail>.Instance, Options.Create(new EmailEntregaOptions()));
            try
            {
                await entrega.Handle(new EntregarEmail(_email.MensagemId, _email.Finalidade), new Envelope(),
                    FinalidadesDeEmailDeTeste.Catalogo, Options.Create(_opcoes), _controle, ct);
            }
            catch (FalhaNoEnvioDeEmailException)
            {
                Interlocked.Increment(ref _falhas);
            }
        }

        public void Liberar() => _liberacao.SetResult();

        public void Dispose()
        {
            _controle.Dispose();
            _metricas.Dispose();
        }

        private void PrepararRepositorio()
        {
            byte[] json = JsonSerializer.SerializeToUtf8Bytes(_email);
            _repositorio.LerMetadadosAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ =>
            {
                Interlocked.Increment(ref _leituras);
                return new MetadadosDoPedidoDeEmail(SituacaoDoPedidoDeEmail.Pendente, _email.Finalidade, 0, null, DateTimeOffset.UtcNow);
            });
            _repositorio.ReservarAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns((int?)1);
            _repositorio.LerConteudoAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(json);
            _repositorio.LiberarReservaAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
            _cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(json);
        }

        private async Task EnviarAsync()
        {
            int atual = Interlocked.Increment(ref _emTransporte);
            Interlocked.Increment(ref _entradas);
            lock (_liberacao) _maximo = Math.Max(_maximo, atual);
            try { await _liberacao.Task; }
            finally { Interlocked.Decrement(ref _emTransporte); }
            throw new TimeoutException();
        }
    }
}
