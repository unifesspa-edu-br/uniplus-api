namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization;

using AwesomeAssertions;

using Confluent.Kafka;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization.RegistroDeAcessoDeTeste;

public sealed class CancelamentoDoRegistroDeAcessoTests
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Prazo = TimeSpan.FromMinutes(1);
    private readonly FakeTimeProvider _relogio = new();
    private readonly IProducer<string, byte[]> _produtor = Substitute.For<IProducer<string, byte[]>>();

    public CancelamentoDoRegistroDeAcessoTests() =>
        _produtor.ProduceAsync(Arg.Any<string>(), Arg.Any<Message<string, byte[]>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new DeliveryResult<string, byte[]>()));

    [Fact]
    public async Task RegistrarAsync_CancelamentoEnquantoEsperaOutraSerializacao_PropagaTokenDoChamador()
    {
        TaskCompletionSource<byte[]> serializacao = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using RegistroDeAcessoKafka registro = Criar(() => serializacao.Task);
        using CancellationTokenSource primeiro = new();
        using CancellationTokenSource segundo = new();
        Task chamadaInicial = registro.RegistrarAsync([Registro()], primeiro.Token);
        Task chamada = registro.RegistrarAsync([Registro()], segundo.Token);
        await segundo.CancelAsync().WaitAsync(Limite);
        await VerificarCancelamentoAsync(chamada, segundo.Token);
        await _produtor.DidNotReceiveWithAnyArgs().ProduceAsync(default(string)!, default!, default).WaitAsync(Limite);
        serializacao.SetResult(SerializadorDoLoteDeTeste.BytesDoLote);
        await chamadaInicial.WaitAsync(Limite);
    }

    [Fact]
    public async Task RegistrarAsync_CancelamentoDuranteSerializacao_PropagaTokenDoChamador()
    {
        TaskCompletionSource<byte[]> serializacao = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using RegistroDeAcessoKafka registro = Criar(() => serializacao.Task);
        using CancellationTokenSource cancelamento = new();
        Task chamada = registro.RegistrarAsync([Registro()], cancelamento.Token);
        await cancelamento.CancelAsync().WaitAsync(Limite);
        await VerificarCancelamentoAsync(chamada, cancelamento.Token);
        await _produtor.DidNotReceiveWithAnyArgs().ProduceAsync(default(string)!, default!, default).WaitAsync(Limite);
        serializacao.SetResult(SerializadorDoLoteDeTeste.BytesDoLote);
        await registro.RegistrarAsync([Registro()], CancellationToken.None).WaitAsync(Limite);
    }

    [Fact]
    public async Task RegistrarAsync_ProdutorCancelaSemTokenAposChamador_PropagaTokenDoChamador()
    {
        TaskCompletionSource<DeliveryResult<string, byte[]>> confirmacao = PrepararConfirmacao();
        using RegistroDeAcessoKafka registro = Criar();
        using CancellationTokenSource cancelamento = new();
        Task chamada = registro.RegistrarAsync([Registro()], cancelamento.Token);
        await cancelamento.CancelAsync().WaitAsync(Limite);
        confirmacao.TrySetCanceled().Should().BeTrue();
        await VerificarCancelamentoAsync(chamada, cancelamento.Token);
    }

    [Fact]
    public async Task RegistrarAsync_PrazoVenceAntesDoCancelamento_FalhaDeGravacao()
    {
        TaskCompletionSource<byte[]> serializacao = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using RegistroDeAcessoKafka registro = Criar(() => serializacao.Task);
        using CancellationTokenSource cancelamento = new();
        Task chamada = registro.RegistrarAsync([Registro()], cancelamento.Token);
        _relogio.Advance(Prazo);
        await cancelamento.CancelAsync().WaitAsync(Limite);
        Func<Task> acao = () => chamada.WaitAsync(Limite);
        (await acao.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>()).Which.InnerException.Should().BeOfType<TimeoutException>();
        await _produtor.DidNotReceiveWithAnyArgs().ProduceAsync(default(string)!, default!, default).WaitAsync(Limite);
        serializacao.SetResult(SerializadorDoLoteDeTeste.BytesDoLote);
        await registro.RegistrarAsync([Registro()], CancellationToken.None).WaitAsync(Limite);
    }

    [Fact]
    public async Task RegistrarAsync_FalhaDoProdutorComChamadorCancelado_FalhaDeGravacao()
    {
        TaskCompletionSource<DeliveryResult<string, byte[]>> confirmacao = PrepararConfirmacao();
        using RegistroDeAcessoKafka registro = Criar();
        using CancellationTokenSource cancelamento = new();
        Task chamada = registro.RegistrarAsync([Registro()], cancelamento.Token);
        await cancelamento.CancelAsync().WaitAsync(Limite);
        confirmacao.SetException(new KafkaException(new Error(ErrorCode.Local_Fail)));
        Func<Task> acao = () => chamada.WaitAsync(Limite);
        (await acao.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>()).Which.InnerException.Should().BeOfType<KafkaException>();
    }

    [Fact]
    public async Task RegistrarAsync_ProdutorCancelaSemTokenEChamadorAtivo_PreservaCancelamento()
    {
        TaskCompletionSource<DeliveryResult<string, byte[]>> confirmacao = PrepararConfirmacao();
        using RegistroDeAcessoKafka registro = Criar();
        using CancellationTokenSource cancelamento = new();
        Task chamada = registro.RegistrarAsync([Registro()], cancelamento.Token);
        confirmacao.TrySetCanceled().Should().BeTrue();
        await VerificarCancelamentoAsync(chamada, default);
    }

    private static async Task VerificarCancelamentoAsync(Task chamada, CancellationToken token)
    {
        Func<Task> acao = () => chamada.WaitAsync(Limite);
        (await acao.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(token);
    }

    private TaskCompletionSource<DeliveryResult<string, byte[]>> PrepararConfirmacao()
    {
        TaskCompletionSource<DeliveryResult<string, byte[]>> confirmacao = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _produtor.ProduceAsync(Arg.Any<string>(), Arg.Any<Message<string, byte[]>>(), Arg.Any<CancellationToken>())
            .Returns(confirmacao.Task);
        return confirmacao;
    }

    private RegistroDeAcessoKafka Criar(Func<Task<byte[]>>? serializacao = null) =>
        new(() => _produtor, serializacao is null ? new SerializadorDoLoteDeTeste() : new SerializadorDoLoteDeTeste(serializacao),
            "topico", Prazo, _relogio);
}
