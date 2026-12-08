namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Idempotency;

using System.Data.Common;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;


public sealed class RecusaNaTransacaoTests
{
    [Theory]
    [InlineData(409, true, true)]
    [InlineData(500, true, false)]
    [InlineData(409, false, false)]
    public async Task ExecutarNaTransacao_RespostaEAviso_ConfirmaOuLibera(int status, bool aviso, bool confirma)
    {
        Cenario cenario = new();
        await cenario.ExecutarAsync(status, aviso);
        if (confirma) await ConferirConfirmacaoAsync(cenario, status);
        else await ConferirLiberacaoAsync(cenario);
    }

    private static async Task ConferirConfirmacaoAsync(Cenario cenario, int status)
    {
        await cenario.Banco.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        await cenario.Store.Received(1).CompleteAsync(cenario.Reserva.Id, status, Arg.Any<string>(), Arg.Any<byte[]>(), cenario.Reserva.ExpiraEm, Arg.Any<CancellationToken>());
        await cenario.Store.DidNotReceive().DeleteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private static async Task ConferirLiberacaoAsync(Cenario cenario)
    {
        await cenario.Banco.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await cenario.Store.Received(1).DeleteAsync(cenario.Reserva.Id, CancellationToken.None);
    }

    private sealed class Cenario
    {
        private readonly DefaultHttpContext _http = new();
        private readonly IUniPlusEncryptionService _cifra = Substitute.For<IUniPlusEncryptionService>();
        public IIdempotencyStore Store { get; } = Substitute.For<IIdempotencyStore>();
        public DbTransaction Banco { get; } = Substitute.For<DbTransaction>();
        public ReservaDeIdempotencia Reserva { get; } = new(Guid.NewGuid(), new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

        public async Task ExecutarAsync(int status, bool aviso)
        {
            Store.PrenderAsync(Reserva.Id, Arg.Any<CancellationToken>()).Returns(true);
            Store.CompleteAsync(Reserva.Id, status, Arg.Any<string>(), Arg.Any<byte[]>(), Reserva.ExpiraEm, Arg.Any<CancellationToken>()).Returns(1);
            _cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(Array.Empty<byte>()));
            IdempotentExecution execucao = ApoioDaExecucaoIdempotente.CriarExecucao(Store, _cifra);
            PosseDaReserva posse = ApoioDaExecucaoIdempotente.CriarPosse(Banco);
            ResourceExecutingContext contexto = ApoioDaExecucaoIdempotente.CriarContexto(_http);
            await using ResponseCapture captura = new(_http.Response);
            using IDisposable ativacao = posse.Pedido.Ativar();
            await execucao.ExecutarNaTransacaoAsync(contexto, () => ResponderAsync(contexto, status, aviso), Reserva, posse, captura);
        }

        private Task<ResourceExecutedContext> ResponderAsync(ResourceExecutingContext contexto, int status, bool aviso)
        {
            if (aviso) AmbienteDoPedido.GravarMesmoNaRecusa();
            _http.Response.StatusCode = status;
            return Task.FromResult(new ResourceExecutedContext(contexto, []) { Result = new StatusCodeResult(status) });
        }
    }
}
