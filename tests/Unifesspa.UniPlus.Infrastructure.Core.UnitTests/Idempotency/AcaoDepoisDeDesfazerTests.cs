namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Idempotency;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

public sealed class AcaoDepoisDeDesfazerTests
{
    [Fact]
    public async Task AposDesfazer_PedidoRecusado_RodaDepoisDeDesfazerEDeSoltarAChave()
    {
        Cenario cenario = new();

        await cenario.ExecutarAsync(409, cenario.AnotarAsync);

        cenario.Passos.Should().Equal("desfaz", "solta a chave", "ação");
    }

    [Fact]
    public async Task AposDesfazer_PedidoConfirmado_NaoRoda()
    {
        Cenario cenario = new();

        await cenario.ExecutarAsync(200, cenario.AnotarAsync);

        cenario.Passos.Should().BeEmpty();
    }

    [Fact]
    public async Task AposDesfazer_AcaoQueFalha_LevaAFalhaSemConfirmarComAChaveSolta()
    {
        Cenario cenario = new();

        Func<Task> execucao = () => cenario.ExecutarAsync(409, static _ => throw new InvalidOperationException("Falha fictícia."));

        await execucao.Should().ThrowAsync<InvalidOperationException>().WithMessage("Falha fictícia.");
        cenario.Passos.Should().StartWith(["desfaz", "solta a chave"]);
        await cenario.Banco.DidNotReceiveWithAnyArgs().CommitAsync(default);
    }

    [Fact]
    public async Task AposDesfazerAsync_SemPedidoAberto_RodaNaHora()
    {
        int execucoes = 0;

        await AmbienteDoPedido.AposDesfazerAsync(_ => { execucoes++; return Task.CompletedTask; }, CancellationToken.None);

        execucoes.Should().Be(1);
    }

    private sealed class Cenario
    {
        private readonly DefaultHttpContext _http = new();
        private readonly IIdempotencyStore _store = Substitute.For<IIdempotencyStore>();
        private readonly IUniPlusEncryptionService _cifra = Substitute.For<IUniPlusEncryptionService>();
        private readonly ReservaDeIdempotencia _reserva = new(Guid.NewGuid(), new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

        public DbTransaction Banco { get; } = Substitute.For<DbTransaction>();
        public List<string> Passos { get; } = [];

        public Cenario()
        {
            Banco.RollbackAsync(Arg.Any<CancellationToken>()).Returns(_ => Anotar("desfaz"));
            _store.DeleteAsync(_reserva.Id, Arg.Any<CancellationToken>()).Returns(_ => Anotar("solta a chave"));
            _store.PrenderAsync(_reserva.Id, Arg.Any<CancellationToken>()).Returns(true);
            _store.CompleteAsync(_reserva.Id, Arg.Any<int>(), Arg.Any<string>(), Arg.Any<byte[]>(), _reserva.ExpiraEm,
                Arg.Any<CancellationToken>()).Returns(1);
            _cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(Array.Empty<byte>()));
        }

        public Task AnotarAsync(CancellationToken cancellationToken) => Anotar("ação");

        public async Task ExecutarAsync(int status, Func<CancellationToken, Task> acao)
        {
            IdempotentExecution execucao = ApoioDaExecucaoIdempotente.CriarExecucao(_store, _cifra);
            PosseDaReserva posse = ApoioDaExecucaoIdempotente.CriarPosse(Banco);
            ResourceExecutingContext contexto = ApoioDaExecucaoIdempotente.CriarContexto(_http);
            await using ResponseCapture captura = new(_http.Response);
            using IDisposable ativacao = posse.Pedido.Ativar();
            await execucao.ExecutarNaTransacaoAsync(contexto, () => ResponderAsync(contexto, status, acao), _reserva, posse, captura);
        }

        private Task<ResourceExecutedContext> ResponderAsync(ResourceExecutingContext contexto, int status, Func<CancellationToken, Task> acao)
        {
            AmbienteDoPedido.Atual!.AposDesfazer(acao);
            _http.Response.StatusCode = status;
            return Task.FromResult(new ResourceExecutedContext(contexto, []) { Result = new StatusCodeResult(status) });
        }

        private Task Anotar(string passo)
        {
            Passos.Add(passo);
            return Task.CompletedTask;
        }
    }
}
