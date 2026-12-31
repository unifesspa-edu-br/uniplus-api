namespace Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

using System.Globalization;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

internal static class LeituraDoEvento
{
    public static RespostaDaAgenda Interpretar(JsonNode? json, string? marca)
    {
        if (json is not JsonObject) return new(DesfechoDaAgenda.FalhaTemporaria);
        if (Texto(json, "status") == "cancelled") return new(DesfechoDaAgenda.Ausente);
        if (marca is not null && Texto(json, "extendedProperties", "private", "marcaDaOperacao") != marca)
            return new(DesfechoDaAgenda.DeOutraOperacao);
        string? etag = Texto(json, "etag");
        string? inicio = Texto(json, "start", "dateTime");
        string? fim = Texto(json, "end", "dateTime");
        if (string.IsNullOrWhiteSpace(etag) || !LerData(inicio, out DateTimeOffset inicioLido) || !LerData(fim, out DateTimeOffset fimLido))
            return new(DesfechoDaAgenda.FalhaTemporaria);
        return Conferencia(json, etag, new(inicioLido, fimLido));
    }

    private static bool LerData(string? texto, out DateTimeOffset data) =>
        DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.None, out data);

    private static RespostaDaAgenda Conferencia(JsonNode json, string etag, HorarioDoEvento horario)
    {
        string? situacao = Texto(json, "conferenceData", "createRequest", "status", "statusCode");
        string? link = LinkDeVideo(json);
        // Sem o estado do pedido de criação, o link presente mostra que a sala já existe.
        if (situacao == "pending" || (situacao is null && link is null)) return Concluida(etag, horario, SituacaoDaConferencia.Pendente, null);
        if (situacao == "failure") return Concluida(etag, horario, SituacaoDaConferencia.Falhou, null);
        if (situacao is not (null or "success")) return new(DesfechoDaAgenda.FalhaTemporaria);
        return Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps
            ? Concluida(etag, horario, SituacaoDaConferencia.Pronta, link)
            : new(DesfechoDaAgenda.FalhaTemporaria);
    }

    private static string? LinkDeVideo(JsonNode json)
    {
        JsonNode? entradas = Campo(json, "conferenceData", "entryPoints");
        if (entradas is not JsonArray lista) return null;
        JsonNode? video = lista.FirstOrDefault(e => Texto(e, "entryPointType") == "video");
        return Texto(video, "uri");
    }

    internal static string? Texto(JsonNode? json, params string[] caminho) => Campo(json, caminho)?.GetValue<string>();

    internal static JsonNode? Campo(JsonNode? json, params string[] caminho)
    {
        foreach (string nome in caminho)
        {
            if (json is not JsonObject objeto) return null;
            json = objeto[nome];
        }
        return json;
    }

    private static RespostaDaAgenda Concluida(string etag, HorarioDoEvento horario, SituacaoDaConferencia situacao, string? link) =>
        new(DesfechoDaAgenda.Concluida, new(etag, horario, situacao, link));
}
