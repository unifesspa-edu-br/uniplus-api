namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using System.Collections.Concurrent;
using System.Net;
using System.Text;

using Unifesspa.UniPlus.Infrastructure.Core.Observability;

/// <summary>A requisição que chegou à rede simulada, com o corpo já lido.</summary>
internal sealed record RequisicaoRegistrada(HttpMethod Metodo, Uri Endereco, string? Autorizacao, string Corpo, bool Rastreavel);

/// <summary>A rede simulada: responde ao endereço do token e ao da consulta com o que o teste definir e guarda o que recebeu.</summary>
internal sealed class ManipuladorDeRespostasSimulado(string enderecoDoToken) : HttpMessageHandler
{
    private readonly ConcurrentQueue<RequisicaoRegistrada> _requisicoes = new();

    internal Func<RequisicaoRegistrada, HttpResponseMessage> DaConsulta { get; set; } = static _ => Resposta(HttpStatusCode.NotFound, string.Empty);

    internal Func<RequisicaoRegistrada, HttpResponseMessage> DoToken { get; set; } = static _ => Resposta(HttpStatusCode.OK, CorpoDoToken("token-de-teste", 300));

    internal IReadOnlyCollection<RequisicaoRegistrada> Requisicoes => _requisicoes;

    internal IEnumerable<RequisicaoRegistrada> PedidosDeToken => _requisicoes.Where(r => r.Endereco.AbsoluteUri == enderecoDoToken);

    internal IEnumerable<RequisicaoRegistrada> Consultas => _requisicoes.Where(r => r.Endereco.AbsoluteUri != enderecoDoToken);

    internal static HttpResponseMessage Resposta(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    internal static string CorpoDoToken(string token, int validadeEmSegundos) =>
        $$"""{ "access_token": "{{token}}", "expires_in": {{validadeEmSegundos}} }""";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string corpo = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        RequisicaoRegistrada registrada = new(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(), corpo, RequisicaoSemRastreamento.DevePermitirRastreamento(request));
        _requisicoes.Enqueue(registrada);

        return registrada.Endereco.AbsoluteUri == enderecoDoToken ? DoToken(registrada) : DaConsulta(registrada);
    }
}
