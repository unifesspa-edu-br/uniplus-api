namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Idempotency;

using System.Data.Common;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using Wolverine.Runtime;

internal static class ApoioDaExecucaoIdempotente
{
    internal static IdempotentExecution CriarExecucao(IIdempotencyStore store, IUniPlusEncryptionService? cifra = null, TimeProvider? tempo = null) =>
        new(store, cifra ?? Substitute.For<IUniPlusEncryptionService>(), Substitute.For<IProblemTypeUriFactory>(),
            tempo ?? new FakeTimeProvider(), new IdempotencyOptions(), NullLogger<IdempotentExecution>.Instance, Substitute.For<IDomainErrorMapper>());

    internal static PosseDaReserva CriarPosse(DbTransaction banco) =>
        new(Substitute.For<IDbContextTransaction>(), new TransacaoDoPedidoComChave(
            Substitute.For<DbConnection>(), banco, Substitute.For<IWolverineRuntime>()));

    internal static ResourceExecutingContext CriarContexto(DefaultHttpContext http) =>
        new(new ActionContext(http, new RouteData(), new()), [], []);

    internal static ResourceExecutingContext CriarContexto(CancellationToken prazo)
    {
        DefaultHttpContext http = new() { RequestAborted = prazo };
        http.Response.Body = new MemoryStream();
        return CriarContexto(http);
    }
}
