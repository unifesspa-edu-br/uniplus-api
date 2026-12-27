namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Storage;

using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

using Minio;
using Minio.DataModel.Args;
using Minio.Exceptions;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// A gravação do arquivo gerado pelo sistema contra um MinIO real, com um usuário de teste limitado por política de acesso.
/// </summary>
[Collection(MinioContainerFixture.CollectionName)]
public sealed class GravacaoDoArquivoGeradoIntegrationTests(MinioContainerFixture minio)
{
    private const string BucketDeEnvio = "uniplus-candidato-envio";
    private const string BucketDefinitivo = "uniplus-candidato-definitivo";

    private const string Politica = """
        {
          "Version": "2012-10-17",
          "Statement": [
            {
              "Sid": "Envio",
              "Effect": "Allow",
              "Action": ["s3:PutObject"],
              "Resource": ["arn:aws:s3:::uniplus-candidato-envio/*"]
            },
            {
              "Sid": "LeituraERemocao",
              "Effect": "Allow",
              "Action": ["s3:GetObject", "s3:DeleteObject"],
              "Resource": ["arn:aws:s3:::uniplus-candidato-definitivo/*"]
            },
            {
              "Sid": "ArquivoGeradoPeloSistema",
              "Effect": "Allow",
              "Action": ["s3:PutObject"],
              "Resource": ["arn:aws:s3:::uniplus-candidato-definitivo/selecao/anexos-do-resultado/*"]
            }
          ]
        }
        """;

    private readonly string _chaveDeAcesso = $"teste{Guid.NewGuid():N}"[..20];
    private readonly string _segredo = Guid.NewGuid().ToString("N");

    [Theory(DisplayName = "O arquivo gravado no caminho dos anexos do resultado é lido de volta com o mesmo SHA-256")]
    [InlineData(4 * 1024)]
    [InlineData((20 * 1024 * 1024) - 1024)]
    public async Task Gravar_NoCaminhoDosAnexos_LeDeVoltaOMesmoConteudo(int tamanho)
    {
        await using ServiceProvider provider = await ProvisionarAsync();
        byte[] conteudo = RandomNumberGenerator.GetBytes(tamanho);
        string chave = ChaveDoAnexo();

        await provider.GetRequiredService<IArmazenamentoDosArquivosVerificados>()
            .GravarAsync(chave, conteudo, TiposDeMidiaDeArquivo.Pdf);

        using IMinioClient raiz = ClienteRaiz();
        await using Stream lido = await raiz.LerAsync(BucketDefinitivo, chave);
        (await SHA256.HashDataAsync(lido)).Should().Equal(SHA256.HashData(conteudo));
        (await raiz.StatObjectAsync(Objeto(chave))).ContentType.Should().Be(TiposDeMidiaDeArquivo.Pdf);
    }

    [Theory(DisplayName = "Fora do caminho dos anexos do resultado, o armazenamento recusa a gravação do mesmo usuário")]
    [InlineData("selecao/documentos-da-inscricao/processo/confirmado.pdf")]
    [InlineData("selecao/documentos-a-publicar/processo/confirmado.pdf")]
    [InlineData("selecao/anexos-do-resultado-outro/confirmado.pdf")]
    public async Task Gravar_ForaDoCaminhoDosAnexos_OArmazenamentoRecusa(string chaveRecusada)
    {
        await using ServiceProvider provider = await ProvisionarAsync();
        IStorageService storage = StorageServiceCollectionExtensions.CriarStorageComCredencialPropria(provider, _chaveDeAcesso, _segredo);
        await storage.GravarAsync(BucketDefinitivo, ChaveDoAnexo(), RandomNumberGenerator.GetBytes(16), TiposDeMidiaDeArquivo.Pdf);

        Func<Task> gravar = () => storage.GravarAsync(
            BucketDefinitivo, chaveRecusada, RandomNumberGenerator.GetBytes(16), TiposDeMidiaDeArquivo.Pdf);

        await gravar.Should().ThrowAsync<MinioException>();
        using IMinioClient raiz = ClienteRaiz();
        await raiz.Invoking(cliente => cliente.StatObjectAsync(Objeto(chaveRecusada))).Should().ThrowAsync<ObjectNotFoundException>();
    }

    private static string ChaveDoAnexo() =>
        $"{CaminhoDosAnexosDoResultado.Prefixo}{Guid.NewGuid():D}/{Guid.NewGuid():D}/confirmado.pdf";

    private static StatObjectArgs Objeto(string chave) => new StatObjectArgs().WithBucket(BucketDefinitivo).WithObject(chave);

    private IMinioClient ClienteRaiz() => new MinioClient().WithEndpoint(minio.Endpoint)
        .WithCredentials(MinioContainerFixture.AccessKey, MinioContainerFixture.SecretKey).Build();

    private async Task<ServiceProvider> ProvisionarAsync()
    {
        using IMinioClient raiz = ClienteRaiz();
        using MemoryStream preparo = new([1]);
        await raiz.EnviarAsync(BucketDefinitivo, "preparo", preparo, "application/octet-stream");
        await minio.CriarUsuarioComPoliticaAsync(Politica, _chaveDeAcesso, _segredo);
        return Provider();
    }

    private Dictionary<string, string?> Configuracao() => new()
    {
        ["Storage:Endpoint"] = minio.Endpoint,
        ["Storage:AccessKey"] = MinioContainerFixture.AccessKey,
        ["Storage:SecretKey"] = MinioContainerFixture.SecretKey,
        // Declarada a região, o cliente não precisa consultar a do bucket.
        ["Storage:Region"] = "us-east-1",
        ["ArquivosDoCandidato:BucketDeEnvio"] = BucketDeEnvio,
        ["ArquivosDoCandidato:BucketDefinitivo"] = BucketDefinitivo,
        ["ArquivosDoCandidato:AccessKey"] = _chaveDeAcesso,
        ["ArquivosDoCandidato:SecretKey"] = _segredo,
    };

    private ServiceProvider Provider()
    {
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(Configuracao()).Build();
        ServiceCollection services = new();
        services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(TimeProvider.System));
        services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(configuracao));
        services.AddUniPlusStorage(configuracao, new HostingEnvironment { EnvironmentName = Environments.Production });
        services.AddUniPlusArquivosVerificados();

        return services.BuildServiceProvider();
    }
}
