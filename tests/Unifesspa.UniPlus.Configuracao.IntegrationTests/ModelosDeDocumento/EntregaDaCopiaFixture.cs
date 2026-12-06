namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Collections.Concurrent;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EntregaDaCopia : ICollectionFixture<EntregaDaCopiaFixture>
{
    public const string Name = "entrega-da-copia-do-modelo";
}

public sealed class EntregaDaCopiaFixture : MonolitoPostgresFixtureBase<ApiDaEntregaDaCopia>
{
    protected override ApiDaEntregaDaCopia CreateFactory(string connectionString) => new(connectionString);
}

public sealed class ApiDaEntregaDaCopia(string connectionString) : MonolitoApiFactory(connectionString, wolverineEnabled: true)
{
    internal RelogioDeTeste Relogio { get; } = new();
    internal AcervoObservado Acervo { get; } = new();
    internal IArquivoArmazenadoStorage Storage { get; } = Substitute.For<IArquivoArmazenadoStorage>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AdicionarAdministradorInstitucionalDeTeste<PermissaoConfiguracao>();
            services.AdicionarRegistroDeDecisoesDeTeste();
            services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(Relogio));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(Relogio));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IAcervoDosModelos>(Acervo));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(Storage));
        });
    }
}

internal sealed class AcervoObservado : IAcervoDosModelos
{
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource> _copias = new();
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource> _falhas = new();
    private readonly ConcurrentDictionary<Guid, int> _quantidades = new();

    public Uri EnderecoDe(string chave) => new($"https://acervo.invalid/{chave}");

    public Task CopiarAsync(ArquivoDoModeloDeDocumento arquivo, CancellationToken cancellationToken)
    {
        if (_falhas.TryGetValue(arquivo.Id, out TaskCompletionSource? falha))
        {
            falha.TrySetResult();
            throw new InvalidOperationException("Acervo indisponível para teste.");
        }
        _quantidades.AddOrUpdate(arquivo.Id, 1, static (_, quantidade) => quantidade + 1);
        _copias.GetOrAdd(arquivo.Id, static _ => new(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();
        return Task.CompletedTask;
    }

    public void Falhar(Guid arquivoId) => _falhas[arquivoId] = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task AguardarFalhaAsync(Guid arquivoId) => _falhas[arquivoId].Task.WaitAsync(TimeSpan.FromSeconds(30));

    public void Restaurar(Guid arquivoId) => _falhas.TryRemove(arquivoId, out _);

    public Task AguardarAsync(Guid arquivoId) =>
        _copias.GetOrAdd(arquivoId, static _ => new(TaskCreationOptions.RunContinuationsAsynchronously)).Task.WaitAsync(TimeSpan.FromSeconds(30));

    public int QuantidadeDeCopias(Guid arquivoId) => _quantidades.GetValueOrDefault(arquivoId);

    public bool Recebeu(Guid arquivoId) => _copias.TryGetValue(arquivoId, out TaskCompletionSource? copia) && copia.Task.IsCompletedSuccessfully;
}
