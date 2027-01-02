namespace Unifesspa.UniPlus.Verificador.IntegrationTests;

using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Minio;
using Minio.DataModel;
using Minio.DataModel.Args;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Armazenamento;
using Unifesspa.UniPlus.Verificador.Configuracao;
using Unifesspa.UniPlus.Verificador.Contratos;
using Unifesspa.UniPlus.Verificador.Observabilidade;
using Unifesspa.UniPlus.Verificador.Pdf;
using Unifesspa.UniPlus.Verificador.Verificacao;

/// <summary>
/// A promoção do arquivo do envio para o armazenamento definitivo, conferida no MinIO real: o efeito vale para o que o
/// candidato confirmou, e só para essa versão.
/// </summary>
[Trait("Category", "Integration")]
[Collection(MinioContainerFixture.CollectionName)]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "xUnit exige tipo de teste público.")]
public sealed class PromocaoNoMinioTests : IAsyncLifetime, IDisposable
{
    private const string BucketDosEnvios = "envios";
    private const string BucketDosArquivos = "arquivos";
    private const string Sha256 = "abc123";

    private readonly MinioContainerFixture _minioDeTeste;
    private readonly string _enviosDosTermos = $"termos-envio-{Guid.NewGuid():N}";
    private readonly string _arquivosDosTermos = $"termos-definitivo-{Guid.NewGuid():N}";
    private readonly ProcessoDeLeitura _leitura = new();
    private IMinioClient _minio = null!;
    private ArmazenamentoMinio _armazenamento = null!;

    public PromocaoNoMinioTests(MinioContainerFixture minioDeTeste)
    {
        _minioDeTeste = minioDeTeste;
    }

    public async Task InitializeAsync()
    {
        _minio = new MinioClient()
            .WithEndpoint(_minioDeTeste.Endpoint)
            .WithCredentials(MinioContainerFixture.AccessKey, MinioContainerFixture.SecretKey)
            .Build();
        _armazenamento = new ArmazenamentoMinio(_minio, new ParDeBuckets(BucketDosEnvios, BucketDosArquivos));

        await CriarBucketAsync(BucketDosEnvios);
        await CriarBucketAsync(BucketDosArquivos);
    }

    public Task DisposeAsync()
    {
        _minio.Dispose();
        return Task.CompletedTask;
    }

    public void Dispose() => _leitura.Dispose();

    [Fact(DisplayName = "Promover com a versão confirmada grava o definitivo com o conteúdo, o tipo e os metadados previstos")]
    public async Task Promover_ComAVersaoConfirmada_GravaODefinitivoComOsMetadadosPrevistos()
    {
        string chaveDeEnvio = ChaveNova("envio");
        string chaveDefinitiva = ChaveNova("definitivo");
        await GravarEnvioAsync(chaveDeEnvio, "conteudo confirmado");
        string etag = (await _armazenamento.ConsultarEnvioAsync(chaveDeEnvio, CancellationToken.None))!.ETag;

        await _armazenamento.PromoverAsync(chaveDeEnvio, etag, chaveDefinitiva, "application/pdf", Sha256, null, CancellationToken.None);

        ObjetoArmazenado definitivo = (await _armazenamento.ConsultarDefinitivoAsync(chaveDefinitiva, CancellationToken.None))!;
        definitivo.Sha256.Should().Be(Sha256);
        definitivo.ETagDoEnvio.Should().Be(etag.Trim('"'));
        (await TipoDoObjetoAsync(chaveDefinitiva)).Should().Be("application/pdf");
        (await ConteudoDoDefinitivoAsync(chaveDefinitiva)).Should().Be("conteudo confirmado");
    }

    [Fact(DisplayName = "Promover com a versão antiga, depois de um novo envio na mesma chave, falha e não grava o definitivo")]
    public async Task Promover_ComOutraVersaoDoEnvio_FalhaESemDefinitivo()
    {
        string chaveDeEnvio = ChaveNova("envio");
        string chaveDefinitiva = ChaveNova("definitivo");
        await GravarEnvioAsync(chaveDeEnvio, "primeira versão");
        string etagConfirmado = (await _armazenamento.ConsultarEnvioAsync(chaveDeEnvio, CancellationToken.None))!.ETag;
        await GravarEnvioAsync(chaveDeEnvio, "segunda versão, enviada depois da confirmação");

        Func<Task> promocao = () => _armazenamento.PromoverAsync(chaveDeEnvio, etagConfirmado, chaveDefinitiva, "application/pdf", Sha256, null, CancellationToken.None);

        await promocao.Should().ThrowAsync<ArmazenamentoException>();
        (await _armazenamento.ConsultarDefinitivoAsync(chaveDefinitiva, CancellationToken.None)).Should().BeNull();
    }

    [Fact(DisplayName = "O original com acréscimo é comparado na promoção, e a entrega repetida responde pelos metadados")]
    public async Task Verificar_OriginalComAcrescimoEEntregaRepetida_DevolveComparadoNasDuas()
    {
        const string Original = "%PDF-1.7\nconteudo original";
        byte[] bytesDoOriginal = Encoding.UTF8.GetBytes(Original);
        InicioEsperado esperado = new(bytesDoOriginal.Length, Convert.ToHexStringLower(SHA256.HashData(bytesDoOriginal)));
        PedidoDeVerificacaoDeArquivo pedido = await PedidoDoEnvioAsync(Original + "\nacrescimo", esperado);
        using MetricasDoVerificador metricas = new(TimeProvider.System);
        VerificarArquivoHandler handler = Handler(metricas);

        ResultadoDaVerificacaoDeArquivo primeiro = await handler.Verificar(pedido, CancellationToken.None);
        ResultadoDaVerificacaoDeArquivo repetido = await handler.Verificar(pedido, CancellationToken.None);

        primeiro.Veredicto.Should().Be(VeredictoDaVerificacao.Verificado);
        primeiro.InicioConferido.Should().BeTrue();
        repetido.Should().Be(primeiro);
        (await _armazenamento.ConsultarDefinitivoAsync(pedido.ChaveDefinitiva, CancellationToken.None))!.InicioConferido.Should().Be(esperado);
    }

    [Fact(DisplayName = "A marca de comparação que veio no envio não chega ao definitivo")]
    public async Task Promover_EnvioComMarcaDeComparacao_NaoACopiaParaODefinitivo()
    {
        string chaveDeEnvio = ChaveNova("envio");
        string chaveDefinitiva = ChaveNova("definitivo");
        await GravarEnvioAsync(chaveDeEnvio, "conteudo confirmado", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["x-amz-meta-inicio-tamanho"] = "8",
            ["x-amz-meta-inicio-sha256"] = Sha256,
        });
        string etag = (await _armazenamento.ConsultarEnvioAsync(chaveDeEnvio, CancellationToken.None))!.ETag;

        await _armazenamento.PromoverAsync(chaveDeEnvio, etag, chaveDefinitiva, "application/pdf", Sha256, null, CancellationToken.None);

        (await _armazenamento.ConsultarDefinitivoAsync(chaveDefinitiva, CancellationToken.None))!.InicioConferido.Should().BeNull();
    }

    private async Task<PedidoDeVerificacaoDeArquivo> PedidoDoEnvioAsync(string conteudo, InicioEsperado esperado)
    {
        string chaveDeEnvio = ChaveNova("envio");
        await GravarEnvioAsync(chaveDeEnvio, conteudo);
        string etag = (await _armazenamento.ConsultarEnvioAsync(chaveDeEnvio, CancellationToken.None))!.ETag;

        return new PedidoDeVerificacaoDeArquivo(
            Guid.NewGuid(), chaveDeEnvio, etag, ChaveNova("definitivo"), FormatoDoArquivo.Pdf, 1024)
        { InicioEsperado = esperado };
    }

    [Fact(DisplayName = "Sem os buckets dos termos, o documento da pessoa candidata é verificado e o termo falha")]
    public async Task Verificar_SemBucketsDosTermos_VerificaDocumentoEIdentificaFalhaDoTermo()
    {
        (await _minio.BucketExistsAsync(new BucketExistsArgs().WithBucket(_enviosDosTermos))).Should().BeFalse();
        (await _minio.BucketExistsAsync(new BucketExistsArgs().WithBucket(_arquivosDosTermos))).Should().BeFalse();
        PedidoDeVerificacaoDeArquivo pedido = await PedidoDoEnvioAsync("%PDF-1.7\nconteudo", new(0, new string('a', 64)));
        pedido = pedido with { InicioEsperado = null };
        using MetricasDoVerificador metricas = new(TimeProvider.System);
        VerificarArquivoHandler handler = Handler(metricas);
        (await handler.Verificar(pedido, CancellationToken.None)).Veredicto.Should().Be(VeredictoDaVerificacao.Verificado);
        (await _armazenamento.ConsultarDefinitivoAsync(pedido.ChaveDefinitiva, CancellationToken.None)).Should().NotBeNull();
        Func<Task> verificarTermo = () => handler.Verificar(pedido with { Destino = DestinoDoResultado.TermosDaBanca }, CancellationToken.None);
        (await verificarTermo.Should().ThrowAsync<ArmazenamentoException>()).Which.ToString().Should().Contain(_arquivosDosTermos);
    }

    private VerificarArquivoHandler Handler(MetricasDoVerificador metricas) =>
        new(new ArmazenamentoMinioPorDestino(_minio, Options.Create(new VerificadorOptions
        {
            Armazenamento = { BucketEnvios = BucketDosEnvios, BucketArquivos = BucketDosArquivos,
                BucketEnviosDosTermos = _enviosDosTermos, BucketArquivosDosTermos = _arquivosDosTermos },
        })), new ConferenciaDaSenhaEmProcessoSeparado(_leitura), new ClamdQueAprova(), metricas, Options.Create(new VerificadorOptions()), NullLogger<VerificarArquivoHandler>.Instance);

    private static string ChaveNova(string prefixo) => $"{prefixo}/{Guid.NewGuid():N}";

    // O contêiner do MinIO é da coleção e já tem os buckets do teste anterior: cria só o que ainda não existe.
    private async Task CriarBucketAsync(string bucket)
    {
        if (!await _minio.BucketExistsAsync(new BucketExistsArgs().WithBucket(bucket)))
        {
            await _minio.MakeBucketAsync(new MakeBucketArgs().WithBucket(bucket));
        }
    }

    private async Task GravarEnvioAsync(string chave, string conteudo, Dictionary<string, string>? cabecalhos = null)
    {
        using MemoryStream dados = new(Encoding.UTF8.GetBytes(conteudo));
        await _minio.PutObjectAsync(new PutObjectArgs()
            .WithBucket(BucketDosEnvios)
            .WithObject(chave)
            .WithStreamData(dados)
            .WithObjectSize(dados.Length)
            .WithContentType("application/octet-stream")
            .WithHeaders(cabecalhos ?? []));
    }

    private async Task<string?> TipoDoObjetoAsync(string chave)
    {
        ObjectStat objeto = await _minio.StatObjectAsync(new StatObjectArgs().WithBucket(BucketDosArquivos).WithObject(chave));
        return objeto.ContentType;
    }

    private async Task<string> ConteudoDoDefinitivoAsync(string chave)
    {
        using MemoryStream destino = new();
        await _minio.GetObjectAsync(new GetObjectArgs()
            .WithBucket(BucketDosArquivos)
            .WithObject(chave)
            .WithCallbackStream((origem, ct) => origem.CopyToAsync(destino, ct)));
        return Encoding.UTF8.GetString(destino.ToArray());
    }

    // O antivírus não faz parte do que este teste confere.
    private sealed class ClamdQueAprova : IClamd
    {
        public Task<ResultadoDoClamd> VerificarAsync(Stream conteudo, CancellationToken cancellationToken) =>
            Task.FromResult(new ResultadoDoClamd(false, null));

        public Task<DateTimeOffset> LerDataDaBaseAsync(CancellationToken cancellationToken) => Task.FromResult(DateTimeOffset.UnixEpoch);
    }
}
