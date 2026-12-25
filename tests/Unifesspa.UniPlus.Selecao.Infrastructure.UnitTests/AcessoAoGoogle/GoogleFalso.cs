namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using System.Net;
using System.Text;

/// <summary>Os três endereços do Google, respondidos em memória, com o registro do que cada chamada levou.</summary>
internal sealed class GoogleFalso : HttpMessageHandler
{
    public const string TrocaDoTokenDoPod = "sts.googleapis.com";
    public const string Assinatura = "iamcredentials.googleapis.com";
    public const string TrocaDaAssinatura = "oauth2.googleapis.com";

    public const string TokenFederado = "token-federado-ficticio";
    public const string PedidoAssinado = "pedido-assinado-ficticio";
    public const string TokenDeAcesso = "token-de-acesso-ficticio";

    private readonly Dictionary<string, Func<Task<HttpResponseMessage>>> _respostas = new(StringComparer.Ordinal);
    private int _tokensEmitidos;

    public GoogleFalso()
    {
        Responder(TrocaDoTokenDoPod, HttpStatusCode.OK, $$"""{"access_token":"{{TokenFederado}}","expires_in":3600}""");
        Responder(Assinatura, HttpStatusCode.OK, $$"""{"keyId":"chave","signedJwt":"{{PedidoAssinado}}"}""");
        _respostas[TrocaDaAssinatura] = () => Task.FromResult(Json(HttpStatusCode.OK, ProximoToken()));
    }

    public List<ChamadaRecebida> Chamadas { get; } = [];

    public void Responder(string endereco, HttpStatusCode status, string corpo) =>
        _respostas[endereco] = () => Task.FromResult(Json(status, corpo));

    public void Responder(string endereco, Func<Task<HttpResponseMessage>> resposta) => _respostas[endereco] = resposta;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string corpo = await request.Content!.ReadAsStringAsync(cancellationToken);
        Chamadas.Add(new ChamadaRecebida(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(), corpo,
            request.Headers.Select(static cabecalho => cabecalho.Key).ToArray()));

        return await _respostas[request.RequestUri!.Host]();
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string corpo) =>
        new(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };

    // O primeiro token tem o nome fixo; os seguintes são numerados, para distinguir um token novo do guardado.
    private string ProximoToken()
    {
        _tokensEmitidos++;
        string token = _tokensEmitidos == 1 ? TokenDeAcesso : $"{TokenDeAcesso}-{_tokensEmitidos}";

        return $$"""{"access_token":"{{token}}","expires_in":3600,"token_type":"Bearer"}""";
    }
}

internal sealed record ChamadaRecebida(HttpMethod Metodo, Uri Endereco, string? Autorizacao, string Corpo, string[] Cabecalhos);
