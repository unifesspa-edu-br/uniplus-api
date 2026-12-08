namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Idempotency;

using System.Security.Cryptography;
using System.Text;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Configuracao.API.Controllers;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

internal sealed class CenarioDeIdempotencia
{
    private const string Rota = "/api/configuracao/admin/termos-consentimento/00000000-0000-0000-0000-000000000001/revisar";
    private readonly IServiceProvider _services;
    private readonly string _usuario;
    private readonly string _chave = Guid.NewGuid().ToString();
    private readonly byte[] _corpo = Encoding.UTF8.GetBytes("""{"texto":"corpo de teste"}""");
    private readonly IIdempotencyStore _store;

    public CenarioDeIdempotencia(IServiceProvider services, string usuario, IUniPlusEncryptionService? cifragem = null, IIdempotencyStore? store = null, TimeProvider? tempo = null)
    {
        _services = services;
        _usuario = usuario;
        _store = store ?? ActivatorUtilities.CreateInstance<EfCoreIdempotencyStore>(services);
        Filter = CriarFiltro(services, _store, usuario, cifragem, tempo);
    }

    public IdempotencyFilter Filter { get; }

    private string Escopo => $"user:{_usuario}";
    private static string Endpoint => $"POST {Rota}";
    private string ResumoDoCorpo => Convert.ToHexStringLower(SHA256.HashData(_corpo));

    public Task<Guid?> ReservarAsync(IIdempotencyStore store, DateTimeOffset inicio, DateTimeOffset fim) =>
        store.TryReserveAsync(Escopo, Endpoint, _chave, ResumoDoCorpo, inicio, fim, CancellationToken.None);

    public ResourceExecutingContext CriarRequisicaoComOutroCorpo()
    {
        ResourceExecutingContext requisicao = CriarRequisicao();
        byte[] corpo = Encoding.UTF8.GetBytes("outro corpo");
        requisicao.HttpContext.Request.Body = new MemoryStream(corpo);
        requisicao.HttpContext.Request.ContentLength = corpo.Length;
        return requisicao;
    }

    public ResourceExecutingContext CriarRequisicao()
    {
        DefaultHttpContext http = new() { RequestServices = _services };
        http.Request.Method = "POST";
        http.Request.Path = Rota;
        http.Request.Headers["Idempotency-Key"] = _chave;
        http.Request.Body = new MemoryStream(_corpo);
        http.Request.ContentLength = _corpo.Length;
        http.Response.Body = new MemoryStream();
        return new ResourceExecutingContext(new ActionContext(http, new RouteData(), AcaoDeRevisarTermo()), [], []);
    }

    private ControllerActionDescriptor AcaoDeRevisarTermo() =>
        _services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .Single(acao => acao.ControllerTypeInfo.AsType() == typeof(TermosConsentimentoController)
                && acao.ActionName == nameof(TermosConsentimentoController.MarcarRevisado));

    public Task<IdempotencyLookupResult> ConsultarReservaAsync() =>
        _store.LookupAsync(Escopo, Endpoint, _chave, ResumoDoCorpo, CancellationToken.None);

    internal static IdempotencyFilter CriarFiltro(IServiceProvider services, IIdempotencyStore store, string usuario, IUniPlusEncryptionService? cifragem = null, TimeProvider? tempo = null)
    {
        tempo ??= services.GetRequiredService<TimeProvider>();
        cifragem ??= services.GetRequiredService<IUniPlusEncryptionService>();
        IUserContext user = Substitute.For<IUserContext>();
        user.IsAuthenticated.Returns(true);
        user.UserId.Returns(usuario);
        return new IdempotencyFilter(
            store, cifragem,
            services.GetRequiredService<IDomainErrorMapper>(), tempo,
            user, services.GetRequiredService<IOptions<IdempotencyOptions>>(),
            new IdempotentExecution(store, cifragem,
                services.GetRequiredService<IProblemTypeUriFactory>(), tempo,
                services.GetRequiredService<IOptions<IdempotencyOptions>>().Value,
                services.GetRequiredService<Microsoft.Extensions.Logging.ILogger<IdempotentExecution>>(),
                services.GetRequiredService<IDomainErrorMapper>()));
    }
}
