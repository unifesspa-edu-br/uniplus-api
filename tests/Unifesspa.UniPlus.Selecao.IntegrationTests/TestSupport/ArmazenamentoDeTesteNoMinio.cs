namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

using Minio;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices;

/// <summary>
/// O armazenamento real da API sobre o MinIO do container de teste: o registro de produção
/// (<see cref="StorageServiceCollectionExtensions.AddUniPlusStorage"/>) com o relógio do processo,
/// apontado para o bucket privado informado.
/// </summary>
internal sealed class ArmazenamentoDeTesteNoMinio
{
    private readonly ServiceProvider _provedor;
    private readonly string _bucket;

    public ArmazenamentoDeTesteNoMinio(MinioContainerFixture minio, string bucketPrivado)
    {
        _bucket = bucketPrivado;
        ServiceCollection servicos = new();
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new RelogioEmMicrossegundos(TimeProvider.System)));
        servicos.AddUniPlusStorage(
            new ConfigurationBuilder().AddInMemoryCollection(ConfiguracaoDoMinio(minio)).Build(),
            new HostingEnvironment { EnvironmentName = Environments.Production });
        _provedor = servicos.BuildServiceProvider();
    }

    public IStorageService Bucketes => _provedor.GetRequiredService<IStorageService>();

    public IMinioClient ClienteInterno =>
        _provedor.GetRequiredKeyedService<IMinioClient>(StorageServiceCollectionExtensions.StorageInternalClientKey);

    public ObjetosDeTesteNoMinio ArquivosArmazenados() => new(Bucketes, ClienteInterno, _bucket);

    private static Dictionary<string, string?> ConfiguracaoDoMinio(MinioContainerFixture minio)
    {
        ArgumentNullException.ThrowIfNull(minio);
        return new()
        {
            ["Storage:Endpoint"] = minio.Endpoint,
            ["Storage:AccessKey"] = MinioContainerFixture.AccessKey,
            ["Storage:SecretKey"] = MinioContainerFixture.SecretKey,
        };
    }
}

internal sealed class ObjetosDeTesteNoMinio(IStorageService storage, IMinioClient cliente, string bucket)
{
    public Task<ObjetoMetadados?> ObterInfoAsync(string chave) => storage.ObterMetadadosAsync(bucket, chave);

    public async Task SalvarConteudoSeladoAsync(string chave, byte[] conteudo, string tipoDeMidia)
    {
        using MemoryStream fluxo = new(conteudo);
        await cliente.EnviarAsync(bucket, chave, fluxo, tipoDeMidia);
    }
}
