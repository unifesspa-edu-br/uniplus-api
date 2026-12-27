namespace Unifesspa.UniPlus.Infrastructure.Core.Storage;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;

public sealed class ArmazenamentoDosArquivosVerificados : IArmazenamentoDosArquivosVerificados
{
    private readonly IStorageService _storage;
    private readonly ArquivosVerificadosOptions _opcoes;

    public ArmazenamentoDosArquivosVerificados(IStorageService storage, IOptions<ArquivosVerificadosOptions> opcoes)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(opcoes);
        _storage = storage;
        _opcoes = opcoes.Value;
    }

    public Task<string> GerarUrlDeEnvioAsync(string chaveDeEnvio, string contentType, TimeSpan expiracao, CancellationToken cancellationToken = default) =>
        _storage.GerarUrlUploadTemporariaAsync(_opcoes.BucketDeEnvio, chaveDeEnvio, expiracao, contentType, cancellationToken);

    public Task<string> GerarUrlDeLeituraAsync(string chaveDefinitiva, string nomeDoArquivo, TimeSpan expiracao, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nomeDoArquivo);
        return _storage.GerarUrlTemporariaComDisposicaoAsync(
            _opcoes.BucketDefinitivo, chaveDefinitiva, expiracao, $"attachment; filename*=UTF-8''{Uri.EscapeDataString(nomeDoArquivo)}", cancellationToken);
    }

    public Task RemoverAsync(string chaveDefinitiva, CancellationToken cancellationToken = default) =>
        _storage.RemoverAsync(_opcoes.BucketDefinitivo, chaveDefinitiva, cancellationToken);

    public Task GravarAsync(string chave, ReadOnlyMemory<byte> conteudo, string tipoDeMidia, CancellationToken cancellationToken = default)
    {
        CaminhoDosAnexosDoResultado.Conferir(chave);
        return _storage.GravarAsync(_opcoes.BucketDefinitivo, chave, conteudo, tipoDeMidia, cancellationToken);
    }
}
