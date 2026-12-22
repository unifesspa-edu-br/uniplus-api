namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using System.Net;
using System.Text;

/// <summary>Respostas do Keycloak e do serviço consultado.</summary>
internal static class RespostasSimuladas
{
    public const string ServidorDoKeycloak = "keycloak.exemplo.test";
    public const string EnderecoDoToken = $"https://{ServidorDoKeycloak}/token";
    public const int ValidadeDoTokenEmSegundos = 300;

    public static HttpResponseMessage Json(string corpo, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Token(string token) =>
        Json($$"""{"access_token":"{{token}}","expires_in":{{ValidadeDoTokenEmSegundos}}}""");

    /// <summary>O Keycloak entrega <c>token-1</c>, <c>token-2</c> e assim por diante.</summary>
    public static Func<RequisicaoRecebida, HttpResponseMessage> TokensNumerados()
    {
        int entregues = 0;
        return _ => Token($"token-{Interlocked.Increment(ref entregues)}");
    }

    /// <summary>
    /// O Keycloak entrega tokens numerados, e o serviço consultado responde 401 aos tokens recusados e 200 aos demais.
    /// </summary>
    public static Func<RequisicaoRecebida, HttpResponseMessage> ServicoQueRecusa(string corpoDoServico, params string[] tokensRecusados)
    {
        Func<RequisicaoRecebida, HttpResponseMessage> keycloak = TokensNumerados();

        return recebida => recebida.Endereco.Host == ServidorDoKeycloak
            ? keycloak(recebida)
            : Json(corpoDoServico, tokensRecusados.Contains(recebida.Token) ? HttpStatusCode.Unauthorized : HttpStatusCode.OK);
    }
}
