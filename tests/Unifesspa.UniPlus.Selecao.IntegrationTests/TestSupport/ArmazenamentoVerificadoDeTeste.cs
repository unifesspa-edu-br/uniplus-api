namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

internal sealed class ArmazenamentoVerificadoDeTeste
{
    private readonly IStorageService _storage;
    private readonly string _envio;
    private readonly string _definitivo;

    public ArmazenamentoVerificadoDeTeste(MinioContainerFixture minio, string nome)
    {
        _envio = $"{nome}-envio";
        _definitivo = $"{nome}-definitivo";
        _storage = new ArmazenamentoDeTesteNoMinio(minio, _envio).Bucketes;
        Verificados = new ArmazenamentoDosArquivosVerificados(_storage, Options.Create(new ArquivosVerificadosOptions
        { BucketDeEnvio = _envio, BucketDefinitivo = _definitivo }));
    }

    public IArmazenamentoDosArquivosVerificados Verificados { get; }

    public async Task PrepararAsync()
    {
        using MemoryStream conteudo = new([1]);
        await _storage.UploadAsync(_envio, "preparo", conteudo, "application/octet-stream");
    }

    public async Task GravarVerificadoAsync(string chave, byte[] conteudo, string tipoDeMidia)
    {
        using MemoryStream fluxo = new(conteudo);
        await _storage.UploadAsync(_definitivo, chave, fluxo, tipoDeMidia);
    }

    public Task<Stream> LerAsync(string chave) => _storage.DownloadAsync(_definitivo, chave);

    public Task<ObjetoMetadados?> ObterInfoAsync(string chave) => _storage.ObterMetadadosAsync(_definitivo, chave);
}
