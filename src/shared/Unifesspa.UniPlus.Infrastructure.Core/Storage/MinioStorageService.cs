namespace Unifesspa.UniPlus.Infrastructure.Core.Storage;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Minio;
using Minio.DataModel;
using Minio.DataModel.Args;
using Minio.Exceptions;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

public sealed class MinioStorageService : IStorageService
{
    /// <summary>
    /// Cache perpétuo: o endereço do objeto público é derivado do conteúdo, e o mesmo endereço nunca
    /// serve outro conteúdo.
    /// </summary>
    private const string CacheControlDoObjetoImutavel = "public, max-age=31536000, immutable";

    private const string PrefixoDeMetadado = "x-amz-meta-";

    /// <summary>
    /// Tipos que o navegador exibe sozinho: abrem na aba que o link abriu, em vez de virar download
    /// com a aba em branco. Os demais (modelos editáveis, por exemplo) só servem baixados.
    /// </summary>
    private static readonly HashSet<string> TiposExibidosNoNavegador = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
    };

    private readonly IMinioClient _minioClient;
    private readonly IMinioClient _presignClient;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<StorageOptions> _opcoes;
    private readonly TimeProvider _relogio;

    public MinioStorageService(
        [FromKeyedServices(StorageServiceCollectionExtensions.StorageInternalClientKey)] IMinioClient minioClient,
        [FromKeyedServices(StorageServiceCollectionExtensions.StoragePublicClientKey)] IMinioClient presignClient,
        IHttpClientFactory httpClientFactory,
        IOptions<StorageOptions> opcoes,
        TimeProvider relogio)
    {
        _minioClient = minioClient;
        _presignClient = presignClient;
        _httpClientFactory = httpClientFactory;
        _opcoes = opcoes;
        _relogio = relogio;
    }

    public async Task<string> UploadAsync(string bucket, string nomeArquivo, Stream conteudo, string contentType, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(conteudo);

        await GarantirBucketExisteAsync(bucket, cancellationToken).ConfigureAwait(false);

        PutObjectArgs args = new PutObjectArgs()
            .WithBucket(bucket)
            .WithObject(nomeArquivo)
            .WithStreamData(conteudo)
            .WithObjectSize(conteudo.Length)
            .WithContentType(contentType);

        await _minioClient.PutObjectAsync(args, cancellationToken).ConfigureAwait(false);
        return $"{bucket}/{nomeArquivo}";
    }

    public async Task<Stream> DownloadAsync(string bucket, string nomeArquivo, CancellationToken cancellationToken = default)
    {
        MemoryStream memoryStream = new();
        GetObjectArgs args = new GetObjectArgs()
            .WithBucket(bucket)
            .WithObject(nomeArquivo)
            .WithCallbackStream(stream => stream.CopyTo(memoryStream));

        await _minioClient.GetObjectAsync(args, cancellationToken).ConfigureAwait(false);
        memoryStream.Position = 0;
        return memoryStream;
    }

    public async Task<Stream> DownloadLimitadoAsync(string bucket, string nomeArquivo, long limiteBytes, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limiteBytes);
        PresignedGetObjectArgs args = new PresignedGetObjectArgs().WithBucket(bucket).WithObject(nomeArquivo).WithExpiry(60);
        string url = await _minioClient.PresignedGetObjectAsync(args).ConfigureAwait(false);
        using HttpClient client = _httpClientFactory.CreateClient(nameof(MinioStorageService));
        using HttpRequestMessage request = new(HttpMethod.Get, url);
        request.Headers.Range = new RangeHeaderValue(0, limiteBytes - 1);
        using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        return await LerRespostaLimitadaAsync(response, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Stream> LerRespostaLimitadaAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable) return new MemoryStream();
        response.EnsureSuccessStatusCode();
        MemoryStream memoria = new();
        Stream conteudo = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (conteudo.ConfigureAwait(false))
            await conteudo.CopyToAsync(memoria, cancellationToken).ConfigureAwait(false);
        memoria.Position = 0;
        return memoria;
    }

    public async Task RemoverAsync(string bucket, string nomeArquivo, CancellationToken cancellationToken = default)
    {
        RemoveObjectArgs args = new RemoveObjectArgs()
            .WithBucket(bucket)
            .WithObject(nomeArquivo);

        try
        {
            await _minioClient.RemoveObjectAsync(args, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ObjectNotFoundException or BucketNotFoundException)
        {
            // Objeto ou bucket ausente é o estado que a remoção pede: o S3 já responde sucesso à
            // chave inexistente, e esta exceção só vem do servidor que a sinaliza ou do bucket
            // ausente — a mesma semântica de ObterMetadadosAsync.
        }
    }

    public async Task<string> GerarUrlTemporariaAsync(string bucket, string nomeArquivo, TimeSpan expiracao, CancellationToken cancellationToken = default)
    {
        PresignedGetObjectArgs args = new PresignedGetObjectArgs()
            .WithBucket(bucket)
            .WithObject(nomeArquivo)
            .WithExpiry((int)expiracao.TotalSeconds);

        // _presignClient (não _minioClient): a URL vai para um cliente externo
        // (browser fora da rede Docker/cluster) — precisa ser assinada com o
        // endpoint público (ver Storage:PublicEndpoint em StorageOptions).
        return await _presignClient.PresignedGetObjectAsync(args).ConfigureAwait(false);
    }

    public async Task<string> GerarUrlTemporariaComDisposicaoAsync(
        string bucket, string nomeArquivo, TimeSpan expiracao, string contentDisposition, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentDisposition);

        PresignedGetObjectArgs args = new PresignedGetObjectArgs()
            .WithBucket(bucket)
            .WithObject(nomeArquivo)
            .WithExpiry((int)expiracao.TotalSeconds)
            .WithHeaders(new Dictionary<string, string> { ["response-content-disposition"] = contentDisposition });

        // _presignClient: a URL vai para o navegador do candidato, fora do cluster.
        return await _presignClient.PresignedGetObjectAsync(args).ConfigureAwait(false);
    }

    public async Task<string> GerarUrlUploadTemporariaAsync(string bucket, string nomeArquivo, TimeSpan expiracao, string contentType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        await GarantirBucketExisteAsync(bucket, cancellationToken).ConfigureAwait(false);

        PresignedPutObjectArgs args = new PresignedPutObjectArgs()
            .WithBucket(bucket)
            .WithObject(nomeArquivo)
            .WithExpiry((int)expiracao.TotalSeconds)
            .WithHeaders(new Dictionary<string, string> { ["Content-Type"] = contentType });

        // A URL assinada não pode ser reescrita: seus parâmetros integram a assinatura.
        return await _presignClient.PresignedPutObjectAsync(args).ConfigureAwait(false);
    }

    public async Task<ObjetoMetadados?> ObterMetadadosAsync(string bucket, string nomeArquivo, CancellationToken cancellationToken = default)
    {
        try
        {
            StatObjectArgs args = new StatObjectArgs().WithBucket(bucket).WithObject(nomeArquivo);
            ObjectStat stat = await _minioClient.StatObjectAsync(args, cancellationToken).ConfigureAwait(false);
            return new ObjetoMetadados(stat.Size, stat.ContentType);
        }
        catch (Exception ex) when (ex is ObjectNotFoundException or BucketNotFoundException)
        {
            return null;
        }
    }

    public async Task<bool> CopiarComoObjetoPublicoAsync(
        string bucketOrigem,
        string chaveOrigem,
        string bucketDestino,
        string chaveDestino,
        ApresentacaoDoObjetoPublico apresentacao,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketOrigem);
        ArgumentException.ThrowIfNullOrWhiteSpace(chaveOrigem);
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketDestino);
        ArgumentException.ThrowIfNullOrWhiteSpace(chaveDestino);
        ArgumentNullException.ThrowIfNull(apresentacao);

        if (await ObterMetadadosAsync(bucketDestino, chaveDestino, cancellationToken).ConfigureAwait(false) is not null) return false;
        Dictionary<string, string> cabecalhos = CriarCabecalhos(bucketOrigem, chaveOrigem, apresentacao);
        await CopiarNoServidorAsync(bucketDestino, chaveDestino, cabecalhos, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static Dictionary<string, string> CriarCabecalhos(string bucket, string chave, ApresentacaoDoObjetoPublico apresentacao)
    {
        Dictionary<string, string> cabecalhos = new(StringComparer.OrdinalIgnoreCase)
        {
            ["x-amz-copy-source"] = AssinaturaS3V4.CaminhoDoObjeto(bucket, chave),
            ["x-amz-metadata-directive"] = "REPLACE",
            ["content-type"] = apresentacao.ContentType,
            ["cache-control"] = CacheControlDoObjetoImutavel,
            ["content-disposition"] = ContentDisposition(apresentacao.ContentType, apresentacao.NomeDeApresentacao, apresentacao.Disposicao),
        };
        foreach ((string nome, string valor) in apresentacao.Procedencia) cabecalhos[PrefixoDeMetadado + nome] = valor;
        return cabecalhos;
    }

    /// <summary>
    /// A cópia no servidor (<c>CopyObject</c> do S3) por requisição assinada aqui, e não pela
    /// biblioteca do MinIO: ela recusa enviar <c>Content-Disposition</c> — só monta, de cabeçalho de
    /// conteúdo, o tipo, o tamanho e o MD5 —, e sem ele o cidadão baixaria um arquivo cujo nome é o
    /// hash. Os bytes continuam sem passar pela aplicação.
    /// </summary>
    private async Task CopiarNoServidorAsync(
        string bucket,
        string chave,
        IReadOnlyDictionary<string, string> cabecalhos,
        CancellationToken cancellationToken)
    {
        StorageOptions opcoes = _opcoes.Value;
        Uri endereco = new($"{(opcoes.UseSSL ? "https" : "http")}://{opcoes.Endpoint}{AssinaturaS3V4.CaminhoDoObjeto(bucket, chave)}");
        (string authorization, string amzDate) = AssinaturaS3V4.Assinar(HttpMethod.Put, endereco, cabecalhos, opcoes, _relogio.GetUtcNow());

        using HttpRequestMessage requisicao = new(HttpMethod.Put, endereco) { Content = new ByteArrayContent([]) };
        requisicao.Headers.TryAddWithoutValidation("Authorization", authorization);
        requisicao.Headers.TryAddWithoutValidation("x-amz-date", amzDate);
        requisicao.Headers.TryAddWithoutValidation("x-amz-content-sha256", AssinaturaS3V4.HashDoCorpoVazio);
        AdicionarCabecalhos(requisicao, cabecalhos);
        using HttpClient httpClient = _httpClientFactory.CreateClient(nameof(MinioStorageService));
        using HttpResponseMessage resposta = await httpClient.SendAsync(requisicao, cancellationToken).ConfigureAwait(false);
        string corpo = await resposta.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        ValidarRespostaDaCopia(resposta, corpo, bucket, chave);
    }

    private static void AdicionarCabecalhos(HttpRequestMessage requisicao, IReadOnlyDictionary<string, string> cabecalhos)
    {
        foreach ((string nome, string valor) in cabecalhos)
        {
            if (!requisicao.Headers.TryAddWithoutValidation(nome, valor))
                requisicao.Content!.Headers.TryAddWithoutValidation(nome, valor);
        }
    }

    private static void ValidarRespostaDaCopia(HttpResponseMessage resposta, string corpo, string bucket, string chave)
    {
        if (!resposta.IsSuccessStatusCode || corpo.Contains("<Error>", StringComparison.Ordinal))
            throw new HttpRequestException($"A cópia para {bucket}/{chave} foi recusada pelo armazenamento ({(int)resposta.StatusCode}): {corpo}", null, resposta.StatusCode);
    }

    /// <summary>
    /// <c>Content-Disposition</c> com o nome em duas formas (RFC 6266): <c>filename*</c> em
    /// UTF-8 codificado (RFC 5987), que todo navegador atual lê, e <c>filename</c> em ASCII para o
    /// cliente que só conhece a forma antiga — com os acentos retirados e o que não couber em ASCII
    /// imprimível trocado por sublinhado. O nome vale também no <c>inline</c>: é o que o navegador
    /// propõe quando o candidato salva o arquivo aberto.
    /// </summary>
    private static string ContentDisposition(string contentType, string nome, DisposicaoDoObjetoPublico entrega)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nome);

        string tipo = contentType.Split(';', 2)[0].Trim();
        string disposicao = entrega == DisposicaoDoObjetoPublico.SegundoOTipo && TiposExibidosNoNavegador.Contains(tipo) ? "inline" : "attachment";

        string composto = nome.Normalize(NormalizationForm.FormC);
        string semAcento = string.Concat(composto
            .Normalize(NormalizationForm.FormD)
            .Where(static c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Select(static c => c is >= ' ' and <= '~' and not '"' and not '\\' ? c : '_'));

        return $"{disposicao}; filename=\"{semAcento}\"; filename*=UTF-8''{Uri.EscapeDataString(composto)}";
    }

    private async Task GarantirBucketExisteAsync(string bucket, CancellationToken cancellationToken)
    {
        if (!_opcoes.Value.CriaBucketAusente)
        {
            return;
        }

        bool existe = await _minioClient.BucketExistsAsync(new BucketExistsArgs().WithBucket(bucket), cancellationToken).ConfigureAwait(false);
        if (!existe)
        {
            await _minioClient.MakeBucketAsync(new MakeBucketArgs().WithBucket(bucket), cancellationToken).ConfigureAwait(false);
        }
    }
}
