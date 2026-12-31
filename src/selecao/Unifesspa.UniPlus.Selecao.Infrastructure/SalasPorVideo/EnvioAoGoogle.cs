namespace Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

internal sealed partial class EnvioAoGoogle(IHttpClientFactory clientes, IAcessoAoGoogle acesso, ILogger logger, string cliente, string escopo)
{
    public async Task<T> EnviarAsync<T>(HttpRequestMessage pedido, string operacao, Func<string?, T> falhaDoAcesso,
        T falhaTemporaria, Func<HttpResponseMessage, CancellationToken, Task<T>> interpretar, CancellationToken ct)
    {
        using CancellationTokenSource prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        prazo.CancelAfter(ClienteHttpDoGoogle.Prazo);
        try
        {
            return await ObterTokenEEnviarAsync(pedido, operacao, falhaDoAcesso, interpretar, prazo.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or JsonException or InvalidOperationException or FormatException)
        {
            RegistrarExcecao(logger, operacao, ex.GetType().Name);
            return falhaTemporaria;
        }
    }

    private async Task<T> ObterTokenEEnviarAsync<T>(HttpRequestMessage pedido, string operacao, Func<string?, T> falhaDoAcesso,
        Func<HttpResponseMessage, CancellationToken, Task<T>> interpretar, CancellationToken ct)
    {
        Result<string> token = await acesso.ObterTokenDeAcessoAsync([escopo], ct).WaitAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (token.IsFailure) return falhaDoAcesso(token.Error?.Code);
        pedido.Options.Set(AutorizacaoNoEnvio.TokenDoPortador, token.Value!);
        return await EnviarComTokenAsync(pedido, operacao, interpretar, ct).ConfigureAwait(false);
    }

    private async Task<T> EnviarComTokenAsync<T>(HttpRequestMessage pedido, string operacao,
        Func<HttpResponseMessage, CancellationToken, Task<T>> interpretar, CancellationToken ct)
    {
        using HttpClient http = clientes.CreateClient(cliente);
        using HttpResponseMessage resposta = await http.SendAsync(pedido, ct).ConfigureAwait(false);
        RegistrarResposta(logger, operacao, (int)resposta.StatusCode);
        return await interpretar(resposta, ct).ConfigureAwait(false);
    }

    public static async Task<bool> LimiteDeUsoAsync(HttpResponseMessage resposta, CancellationToken ct)
    {
        JsonNode? json = await JsonNode.ParseAsync(await resposta.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
        JsonNode? erro = json?["error"];
        return erro?["status"]?.GetValue<string>() == "RESOURCE_EXHAUSTED"
            || TemMotivo(erro?["errors"], "rateLimitExceeded", "userRateLimitExceeded", "quotaExceeded")
            || TemMotivo(erro?["details"], "RATE_LIMIT_EXCEEDED");
    }

    private static bool TemMotivo(JsonNode? itens, params string[] motivos) =>
        itens is JsonArray lista && lista.Any(item => motivos.Contains(item?["reason"]?.GetValue<string>(), StringComparer.Ordinal));

    [LoggerMessage(Level = LogLevel.Information, Message = "Google: {Operacao}, resposta HTTP {Codigo}.")]
    private static partial void RegistrarResposta(ILogger logger, string operacao, int codigo);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google: {Operacao}, falha {Tipo}.")]
    private static partial void RegistrarExcecao(ILogger logger, string operacao, string tipo);
}
