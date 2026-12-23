namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

/// <summary>
/// Um cálculo pedido pela rota que para depois de ler as inscrições e antes de gravar, com as travas que tomou, até o teste mandar
/// concluir.
/// </summary>
internal sealed class CalculoParadoDeTeste : IAsyncDisposable
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);
    private readonly TaskCompletionSource _parou = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _concluir = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private Task<HttpResponseMessage>? _pedido;

    internal CalculoParadoDeTeste(CascadingFixture fixture) =>
        _host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, antesDeGravar: _ => PararAsync());

    /// <summary>Pede o cálculo e espera ele parar.</summary>
    internal async Task PedirAsync(Cenario cenario, string conta)
    {
        _pedido = CalculoPelaRotaDeTeste.PedirAsync(_host, cenario, conta);
        Task primeiro = await Task.WhenAny(_parou.Task, _pedido).WaitAsync(Limite);
        ReferenceEquals(primeiro, _parou.Task).Should().BeTrue("o cálculo precisa chegar à gravação antes de responder");
    }

    internal Task<HttpResponseMessage> ConcluirAsync()
    {
        _concluir.TrySetResult();
        return _pedido!.WaitAsync(Limite);
    }

    public async ValueTask DisposeAsync()
    {
        _concluir.TrySetResult();
        if (_pedido is not null) await Task.WhenAny(_pedido);
        await _host.DisposeAsync();
    }

    private Task PararAsync()
    {
        _parou.TrySetResult();
        return _concluir.Task;
    }
}
