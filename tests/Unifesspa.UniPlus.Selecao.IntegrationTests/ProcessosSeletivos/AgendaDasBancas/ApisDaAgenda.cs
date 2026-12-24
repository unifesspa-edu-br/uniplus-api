namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;

/// <summary>
/// As APIs que os testes de uma classe da agenda dividem, encerradas quando a classe termina. Uma API por teste gera de novo o código
/// do Wolverine em cada uma, e a memória dessa geração não volta ao processo de teste.
/// </summary>
public sealed class ApisDaAgenda : IAsyncLifetime
{
    private readonly Dictionary<bool, WebApplicationFactory<HostAssemblyMarker>> _apis = [];

    internal WebApplicationFactory<HostAssemblyMarker> Obter(bool registroForaDoAr, Func<WebApplicationFactory<HostAssemblyMarker>> criar)
    {
        if (_apis.TryGetValue(registroForaDoAr, out WebApplicationFactory<HostAssemblyMarker>? api))
            return api;

        api = criar();
        _apis.Add(registroForaDoAr, api);
        return api;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (WebApplicationFactory<HostAssemblyMarker> api in _apis.Values)
            await api.DisposeAsync();
    }
}
