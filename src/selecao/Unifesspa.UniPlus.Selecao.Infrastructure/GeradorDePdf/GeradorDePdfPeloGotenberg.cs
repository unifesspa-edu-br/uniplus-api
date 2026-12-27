namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;

using System.Net;
using System.Text;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Polly.Timeout;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Gera o PDF pela conversão de HTML do Gotenberg 9. Registra só tamanho, código HTTP e duração, e não lê o corpo de uma
/// resposta de erro, que pode repetir trechos do pedido.
/// </summary>
internal sealed partial class GeradorDePdfPeloGotenberg : IGeradorDePdf
{
    /// <summary>Quantas regras de arquivamento e de acessibilidade o PDF devolvido ainda descumpre; zero quando cumpre todas.</summary>
    private const string CabecalhoDeRegrasDescumpridas = "Gotenberg-Remediation-Residual";

    private const string RotaDaConversao = "forms/chromium/convert/html";

    // A redução de tamanho vem antes: depois dela, o ajuste confere o arquivo que será devolvido.
    private const string AjusteParaPdfAcessivelEDeArquivamento =
        $$"""[{"op":"optimize"},{"op":"remediate","profile":["PDF/A-2b","PDF/UA-1"],"language":"{{PaginaHtmlDoDocumento.Idioma}}"}]""";

    // O serviço recusa o pedido que traz campo desconhecido: os nomes são os da versão 9.
    private static readonly (string Nome, string Valor)[] CamposDaConversao =
    [
        ("paperSize", "A4"),
        ("marginTop", "1.5cm"),
        ("marginLeft", "1.5cm"),
        ("marginRight", "1.5cm"),
        ("nativeTaggedPdf", "true"),
        ("stages", AjusteParaPdfAcessivelEDeArquivamento),
    ];

    private readonly HttpClient _cliente;
    private readonly GeradorDePdfOptions _opcoes;
    private readonly TimeProvider _relogio;
    private readonly ILogger<GeradorDePdfPeloGotenberg> _logger;

    public GeradorDePdfPeloGotenberg(
        HttpClient cliente,
        IOptions<GeradorDePdfOptions> opcoes,
        TimeProvider relogio,
        ILogger<GeradorDePdfPeloGotenberg> logger)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(logger);

        _cliente = cliente;
        _opcoes = opcoes.Value;
        _relogio = relogio;
        _logger = logger;
    }

    public async Task<byte[]> GerarAsync(DocumentoComTabelas documento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        cancellationToken.ThrowIfCancellationRequested();
        ExigirEndereco();

        using MultipartFormDataContent pedido = MontarPedido(documento);
        long tamanhoDoPedido = ExigirTamanhoAceito(pedido);

        return await ConverterRegistrandoAsync(pedido, tamanhoDoPedido, cancellationToken).ConfigureAwait(false);
    }

    private void ExigirEndereco()
    {
        if (!_opcoes.TemEndereco)
        {
            throw new FalhaNaGeracaoDoPdfException(MotivoDaFalhaNaGeracaoDoPdf.NaoConfigurado, causa: null);
        }
    }

    private static MultipartFormDataContent MontarPedido(DocumentoComTabelas documento)
    {
        MultipartFormDataContent pedido = new()
        {
            { ArquivoHtml(PaginaHtmlDoDocumento.Montar(documento)), "files", "index.html" },
            { ArquivoHtml(PaginaHtmlDoDocumento.Rodape(documento.Assinantes)), "files", "footer.html" },
        };

        foreach ((string nome, string valor) in CamposDo(documento))
        {
            pedido.Add(new StringContent(valor), nome);
        }

        return pedido;
    }

    private static IEnumerable<(string Nome, string Valor)> CamposDo(DocumentoComTabelas documento) =>
    [
        .. CamposDaConversao,
        ("marginBottom", MargemDoRodape.Da(documento)),
        .. documento.Orientacao == OrientacaoDaPagina.Deitada ? [("landscape", "true")] : Array.Empty<(string, string)>(),
    ];

    private static StringContent ArquivoHtml(string conteudo) => new(conteudo, Encoding.UTF8, "text/html");

    private long ExigirTamanhoAceito(MultipartFormDataContent pedido)
    {
        long tamanho = pedido.Headers.ContentLength
            ?? throw new InvalidOperationException("O tamanho do pedido de conversão precisa ser conhecido antes do envio.");

        if (tamanho > _opcoes.TamanhoMaximoDoPedidoEmBytes)
        {
            LogPedidoGrandeDemais(_logger, tamanho);
            throw new FalhaNaGeracaoDoPdfException(MotivoDaFalhaNaGeracaoDoPdf.DocumentoGrandeDemais, causa: null);
        }

        return tamanho;
    }

    private async Task<byte[]> ConverterRegistrandoAsync(
        MultipartFormDataContent pedido, long tamanhoDoPedido, CancellationToken cancellationToken)
    {
        long inicio = _relogio.GetTimestamp();
        try
        {
            byte[] pdf = await ConverterNoTempoTotalAsync(pedido, cancellationToken).ConfigureAwait(false);
            double duracaoEmMs = _relogio.GetElapsedTime(inicio).TotalMilliseconds;
            LogPdfGerado(_logger, tamanhoDoPedido, pdf.Length, duracaoEmMs);
            return pdf;
        }
        catch (FalhaNaGeracaoDoPdfException falha)
        {
            int? codigoHttp = (int?)(falha.InnerException as HttpRequestException)?.StatusCode;
            LogFalha(_logger, falha.Motivo, codigoHttp, tamanhoDoPedido, _relogio.GetElapsedTime(inicio).TotalMilliseconds);
            throw;
        }
    }

    private async Task<byte[]> ConverterNoTempoTotalAsync(
        MultipartFormDataContent pedido, CancellationToken cancellationToken)
    {
        using CancellationTokenSource tempoTotal = new(_opcoes.TempoTotal, _relogio);
        using CancellationTokenSource limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, tempoTotal.Token);
        try
        {
            return await EnviarAsync(pedido, limite.Token).ConfigureAwait(false);
        }
        catch (HttpRequestException falha)
        {
            throw new FalhaNaGeracaoDoPdfException(MotivoDaFalhaNaGeracaoDoPdf.Indisponivel, falha);
        }
        catch (Exception falha) when (TempoEsgotado(falha, cancellationToken))
        {
            throw new FalhaNaGeracaoDoPdfException(MotivoDaFalhaNaGeracaoDoPdf.TempoEsgotado, falha);
        }
    }

    private static bool TempoEsgotado(Exception falha, CancellationToken canceladoPorQuemChamou) =>
        falha is TimeoutRejectedException
        || (falha is OperationCanceledException && !canceladoPorQuemChamou.IsCancellationRequested);

    private async Task<byte[]> EnviarAsync(MultipartFormDataContent pedido, CancellationToken cancellationToken)
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Post, RotaDaConversao) { Content = pedido };
        using HttpResponseMessage resposta = await _cliente
            .SendAsync(requisicao, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        ExigirCodigo200(resposta.StatusCode);
        byte[] conteudo = await LerAteOLimiteAsync(resposta, cancellationToken).ConfigureAwait(false);
        ExigirAssinaturaDoPdf(conteudo, resposta.StatusCode);
        ExigirAcessibilidadeConfirmada(resposta);

        return conteudo;
    }

    private static void ExigirCodigo200(HttpStatusCode codigo)
    {
        if (codigo != HttpStatusCode.OK)
        {
            throw FalhaDaResposta(MotivoDoCodigo(codigo), codigo);
        }
    }

    private static void ExigirAssinaturaDoPdf(byte[] conteudo, HttpStatusCode codigo)
    {
        if (!AssinaturaDoPdf.Confere(conteudo))
        {
            throw FalhaDaResposta(MotivoDaFalhaNaGeracaoDoPdf.RespostaInvalida, codigo);
        }
    }

    // O serviço manda o cabeçalho em toda conversão com ajuste, inclusive com zero. Sem ele não há
    // confirmação de que o PDF cumpre as regras, por isso a ausência também falha.
    private static void ExigirAcessibilidadeConfirmada(HttpResponseMessage resposta)
    {
        if (!resposta.Headers.TryGetValues(CabecalhoDeRegrasDescumpridas, out IEnumerable<string>? valores)
            || valores.Any(static valor => valor != "0"))
        {
            throw FalhaDaResposta(MotivoDaFalhaNaGeracaoDoPdf.AcessibilidadeDescumprida, resposta.StatusCode);
        }
    }

    private async Task<byte[]> LerAteOLimiteAsync(HttpResponseMessage resposta, CancellationToken cancellationToken)
    {
        try
        {
            await resposta.Content
                .LoadIntoBufferAsync(_opcoes.TamanhoMaximoDoPdfEmBytes, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (HttpRequestException falha) when (falha.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw FalhaDaResposta(MotivoDaFalhaNaGeracaoDoPdf.RespostaInvalida, resposta.StatusCode);
        }

        return await resposta.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }

    private static MotivoDaFalhaNaGeracaoDoPdf MotivoDoCodigo(HttpStatusCode codigo) => codigo switch
    {
        HttpStatusCode.RequestEntityTooLarge => MotivoDaFalhaNaGeracaoDoPdf.DocumentoGrandeDemais,
        HttpStatusCode.TooManyRequests or >= HttpStatusCode.InternalServerError => MotivoDaFalhaNaGeracaoDoPdf.Indisponivel,
        >= HttpStatusCode.BadRequest => MotivoDaFalhaNaGeracaoDoPdf.PedidoRecusado,
        _ => MotivoDaFalhaNaGeracaoDoPdf.RespostaInvalida,
    };

    private static FalhaNaGeracaoDoPdfException FalhaDaResposta(MotivoDaFalhaNaGeracaoDoPdf motivo, HttpStatusCode codigo) =>
        new(motivo, new HttpRequestException("Resposta não aceita do serviço que gera PDF.", inner: null, codigo));

    [LoggerMessage(Level = LogLevel.Information,
        Message = "PDF gerado. TamanhoDoPedido={TamanhoDoPedido} TamanhoDoPdf={TamanhoDoPdf} DuracaoEmMs={DuracaoEmMs}")]
    private static partial void LogPdfGerado(ILogger logger, long tamanhoDoPedido, int tamanhoDoPdf, double duracaoEmMs);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "A geração do PDF falhou. Motivo={Motivo} CodigoHttp={CodigoHttp} TamanhoDoPedido={TamanhoDoPedido} DuracaoEmMs={DuracaoEmMs}")]
    private static partial void LogFalha(
        ILogger logger, MotivoDaFalhaNaGeracaoDoPdf motivo, int? codigoHttp, long tamanhoDoPedido, double duracaoEmMs);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "O pedido de conversão em PDF passa do tamanho aceito e não foi enviado. TamanhoDoPedido={TamanhoDoPedido}")]
    private static partial void LogPedidoGrandeDemais(ILogger logger, long tamanhoDoPedido);
}
