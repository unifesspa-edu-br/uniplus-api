namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Options;

using Minio.DataModel;
using Minio.DataModel.Args;

using Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;
using Unifesspa.UniPlus.Configuracao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

internal sealed class AcervoDosModelosDeTeste(ConfiguracaoDbFixture banco, MinioContainerFixture minio)
{
    private const string BucketPrivado = "uniplus-modelos-configuracao-tests";
    private readonly ArmazenamentoDeTesteNoMinio _storage = new(minio, BucketPrivado);
    public static readonly TimeProvider Relogio = new RelogioFixo();
    public static readonly byte[] Conteudo = Encoding.UTF8.GetBytes("conteúdo do modelo de documento");

    public Task ProvisionarAsync() => minio.ProvisionarAcervoPublicoAsync();
    public UniPlusDbContext Contexto() => banco.CreateDbContext("persona-acervo-modelo");
    public Uri Endereco(ArquivoDoModeloDeDocumento arquivo) => new($"{minio.EnderecoDoAcervoPublico}/{arquivo.ChaveNoAcervoPublico}");

    public static async Task<HttpResponseMessage> LerAsync(Uri endereco)
    {
        using HttpClient client = new();
        return await client.GetAsync(endereco);
    }

    public async Task<List<string>> ObjetosAsync(Guid modeloId)
    {
        List<string> chaves = [];
        ListObjectsArgs args = new ListObjectsArgs().WithBucket(MinioContainerFixture.BucketDoAcervoPublico)
            .WithPrefix($"configuracao/modelos-documento/{modeloId:D}/").WithRecursive(true);
        await foreach (Item item in _storage.ClienteInterno.ListObjectsEnumAsync(args)) chaves.Add(item.Key);
        return chaves;
    }

    public static ModeloDeDocumento Criar(UniPlusDbContext db)
    {
        Guid tipo = TipoDocumentoDeTeste.Criar(db).Id;
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new($"Modelo {Guid.NewGuid():D}", null, tipo)).Value!;
        db.ModelosDeDocumentoDoCadastro.Add(modelo);
        return modelo;
    }

    public async Task<ArquivoDoModeloDeDocumento> ConfirmarAsync(ModeloDeDocumento modelo, string formato)
    {
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "Declaração modelo", Relogio, TimeSpan.FromHours(1)).Value!;
        string hash = Convert.ToHexStringLower(SHA256.HashData(Conteudo));
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, Conteudo.Length, hash, Relogio.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        using MemoryStream conteudo = new(Conteudo);
        await _storage.ClienteInterno.EnviarAsync(BucketPrivado, arquivo.ObjectKeyConfirmado!, conteudo, arquivo.TipoDeMidia);
        return arquivo;
    }

    public Task CopiarAsync(UniPlusDbContext db, Guid modeloId, Guid arquivoId) => CopiaDoArquivoDoModeloHandler.Handle(
        new CopiaDoArquivoDoModeloSolicitadaEvent(modeloId, arquivoId, Relogio.GetUtcNow()), new ModeloDeDocumentoRepository(db),
        new AcervoDosModelosService(() => _storage.Bucketes, Options.Create(new ArquivosVerificadosOptions { BucketDefinitivo = BucketPrivado }),
            Options.Create(new AcervoPublicoOptions { Bucket = MinioContainerFixture.BucketDoAcervoPublico })), Relogio, default);

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
