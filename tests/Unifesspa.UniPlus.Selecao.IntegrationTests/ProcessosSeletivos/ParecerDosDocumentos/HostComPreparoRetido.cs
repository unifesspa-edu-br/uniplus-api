namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>A API em que o preparo do parecer para ao cifrar o conteúdo, até o teste o liberar.</summary>
internal sealed class HostComPreparoRetido : IAsyncDisposable
{
    private static readonly TimeSpan EsperaMaximaPeloPreparo = TimeSpan.FromMinutes(1);
    private readonly TaskCompletionSource _preparando = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberado = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal HostComPreparoRetido(CascadingFixture fixture) => Host = fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<ICifradorDoParecer>(Reter))));

    internal WebApplicationFactory<HostAssemblyMarker> Host { get; }

    internal Task AguardarOPreparoAsync() => _preparando.Task.WaitAsync(EsperaMaximaPeloPreparo);

    internal void Liberar() => _liberado.TrySetResult();

    // O teste que falha antes de liberar deixaria o pedido parado e o descarte da API à espera dele.
    public async ValueTask DisposeAsync()
    {
        Liberar();
        await Host.DisposeAsync();
    }

    private ICifradorDoParecer Reter(IServiceProvider servicos)
    {
        CifradorDoParecer cifrador = ActivatorUtilities.CreateInstance<CifradorDoParecer>(servicos);
        ICifradorDoParecer retido = Substitute.For<ICifradorDoParecer>();
        retido.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>()).Returns(async chamada =>
        {
            _preparando.TrySetResult();
            await _liberado.Task;
            return await cifrador.CifrarAsync(chamada.Arg<ParecerEmClaro>(), chamada.Arg<CancellationToken>());
        });
        return retido;
    }
}
