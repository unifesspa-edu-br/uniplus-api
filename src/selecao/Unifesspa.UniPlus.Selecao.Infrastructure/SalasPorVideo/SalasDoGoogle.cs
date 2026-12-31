namespace Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

internal sealed partial class SalasDoGoogle(IHttpClientFactory clientes, IAcessoAoGoogle acesso, ILogger<SalasDoGoogle> logger) : ISalasDoGoogle
{
    internal const string NomeDoCliente = "google-salas";
    private const string Escopo = "https://www.googleapis.com/auth/meetings.space.settings";

    public Task<RespostaDaSala> LocalizarAsync(string link, CancellationToken ct)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps ||
            uri.Host != "meet.google.com" || !string.IsNullOrEmpty(uri.UserInfo) || !uri.IsDefaultPort ||
            !CodigoDaReuniao().IsMatch(uri.AbsolutePath)) return Task.FromResult(new RespostaDaSala(DesfechoDaSala.FalhaDefinitiva));
        return EnviarAsync(HttpMethod.Get, "spaces/" + uri.AbsolutePath[1..], null, "localizar sala", ct);
    }

    public Task<RespostaDaSala> ConsultarAsync(string nomeDaSala, CancellationToken ct) =>
        EnviarParaSalaAsync(HttpMethod.Get, nomeDaSala, null, null, "consultar sala", ct);

    public Task<RespostaDaSala> RestringirAsync(string nomeDaSala, CancellationToken ct) =>
        EnviarParaSalaAsync(HttpMethod.Patch, nomeDaSala, "config.accessType", new { config = new { accessType = "RESTRICTED" } }, "restringir sala", ct);

    public Task<RespostaDaSala> DefinirGravacaoAsync(string nomeDaSala, bool ligada, CancellationToken ct) =>
        EnviarParaSalaAsync(HttpMethod.Patch, nomeDaSala, "config.artifactConfig.recordingConfig.autoRecordingGeneration",
            new { config = new { artifactConfig = new { recordingConfig = new { autoRecordingGeneration = ligada ? "ON" : "OFF" } } } }, "definir gravação", ct);

    private Task<RespostaDaSala> EnviarParaSalaAsync(HttpMethod metodo, string nome, string? mascara, object? corpo, string operacao, CancellationToken ct)
    {
        if (!NomeValido(nome)) return Task.FromResult(new RespostaDaSala(DesfechoDaSala.FalhaDefinitiva));
        string caminho = "spaces/" + Uri.EscapeDataString(nome[7..]);
        if (mascara is not null) caminho += "?updateMask=" + mascara;
        return EnviarAsync(metodo, caminho, corpo, operacao, ct);
    }

    private static bool NomeValido(string nome) => !string.IsNullOrEmpty(nome) && nome.StartsWith("spaces/", StringComparison.Ordinal)
        && nome.Length > 7 && nome[7..] is not ("." or "..") && !nome[7..].Contains('/', StringComparison.Ordinal);

    private async Task<RespostaDaSala> EnviarAsync(HttpMethod metodo, string caminho, object? corpo, string operacao, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(metodo, caminho);
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        var envio = new EnvioAoGoogle(clientes, acesso, logger, NomeDoCliente, Escopo);
        return await envio.EnviarAsync(pedido, operacao, FalhaDoAcesso, new(DesfechoDaSala.FalhaTemporaria),
            InterpretarAsync, ct).ConfigureAwait(false);
    }

    private static RespostaDaSala FalhaDoAcesso(string? codigo) => new(codigo switch
    {
        AcessoAoGoogleErrorCodes.Desligado => DesfechoDaSala.IntegracaoDesligada,
        AcessoAoGoogleErrorCodes.NaoObtido => DesfechoDaSala.FalhaTemporaria,
        _ => DesfechoDaSala.FalhaDefinitiva,
    });

    private static async Task<RespostaDaSala> InterpretarAsync(HttpResponseMessage resposta, CancellationToken ct)
    {
        int codigo = (int)resposta.StatusCode;
        if (codigo == 403 && await EnvioAoGoogle.LimiteDeUsoAsync(resposta, ct).ConfigureAwait(false)) return new(DesfechoDaSala.FalhaTemporaria);
        if (!resposta.IsSuccessStatusCode) return new(Classificar(codigo));
        JsonNode? json = await JsonNode.ParseAsync(await resposta.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
        return InterpretarSala(json);
    }

    private static RespostaDaSala InterpretarSala(JsonNode? json)
    {
        if (json is null) return new(DesfechoDaSala.FalhaTemporaria);
        string? nome = json["name"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(nome)) return new(DesfechoDaSala.FalhaTemporaria);
        JsonNode? config = json["config"];
        string? acesso = config?["accessType"]?.GetValue<string>();
        return new(DesfechoDaSala.Concluida, new(nome, acesso == "RESTRICTED", LerGravacao(config)));
    }

    private static bool? LerGravacao(JsonNode? config) =>
        config?["artifactConfig"]?["recordingConfig"]?["autoRecordingGeneration"]?.GetValue<string>() switch
        { "ON" => true, "OFF" => false, _ => null };

    private static DesfechoDaSala Classificar(int codigo) => codigo switch
    {
        404 or 410 => DesfechoDaSala.Ausente,
        408 or 429 or >= 500 and <= 599 => DesfechoDaSala.FalhaTemporaria,
        _ => DesfechoDaSala.FalhaDefinitiva,
    };

    [GeneratedRegex("^/[a-z]{3}-[a-z]{4}-[a-z]{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex CodigoDaReuniao();
}
