namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using System.Net;

using AwesomeAssertions;

/// <summary>Uma parte do formulário recebido pela rede simulada.</summary>
internal sealed record ParteRecebida(string? Nome, string? Arquivo, string Conteudo);

/// <summary>
/// Substitui a rede e mantém a política de repetição e de tempo do registro real. Cada chamada recebe a resposta da sua
/// ordem, contada desde 1.
/// </summary>
internal sealed class RedeSimulada(Func<int, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
{
    /// <summary>Quantas regras de acessibilidade o PDF ainda descumpre, como o serviço informa na resposta.</summary>
    public const string CabecalhoDeRegrasDescumpridas = "Gotenberg-Remediation-Residual";

    private readonly TaskCompletionSource _primeiraChamada = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public static byte[] Pdf => "%PDF-1.7 conteúdo"u8.ToArray();

    public Task PrimeiraChamada => _primeiraChamada.Task;

    public List<Uri?> Enderecos { get; } = [];

    public List<IReadOnlyList<ParteRecebida>> Formularios { get; } = [];

    public List<long?> Tamanhos { get; } = [];

    public int Chamadas => Enderecos.Count;

    public static RedeSimulada QueResponde(HttpStatusCode codigo, byte[] corpo) =>
        new((_, _) => Task.FromResult(Resposta(codigo, new ByteArrayContent(corpo))));

    public static RedeSimulada QueResponde(HttpContent corpo) =>
        new((_, _) => Task.FromResult(Resposta(HttpStatusCode.OK, corpo)));

    public static RedeSimulada QueNuncaResponde() => new(async (_, cancellationToken) =>
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("A espera sem fim só termina por cancelamento.");
    });

    /// <summary>A resposta de sucesso informa que o PDF não descumpre nenhuma regra de acessibilidade.</summary>
    public static HttpResponseMessage Resposta(HttpStatusCode codigo, HttpContent corpo)
    {
        HttpResponseMessage resposta = new(codigo) { Content = corpo };
        if (codigo == HttpStatusCode.OK)
        {
            resposta.Headers.Add(CabecalhoDeRegrasDescumpridas, "0");
        }

        return resposta;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Enderecos.Add(request.RequestUri);
        Tamanhos.Add(request.Content?.Headers.ContentLength);
        Formularios.Add(await LerPartesAsync(request.Content, cancellationToken));
        _primeiraChamada.TrySetResult();

        return await responder(Chamadas, cancellationToken);
    }

    private static async Task<IReadOnlyList<ParteRecebida>> LerPartesAsync(HttpContent? corpo, CancellationToken cancellationToken)
    {
        List<ParteRecebida> partes = [];

        foreach (HttpContent parte in corpo.Should().BeOfType<MultipartFormDataContent>().Subject)
        {
            partes.Add(new ParteRecebida(
                parte.Headers.ContentDisposition?.Name,
                parte.Headers.ContentDisposition?.FileName,
                await parte.ReadAsStringAsync(cancellationToken)));
        }

        return partes;
    }
}
