namespace Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

using System.Text.Json.Nodes;

internal static class ConvidadosDoEvento
{
    public static bool Iguais(JsonNode? evento, IReadOnlyCollection<string> enderecos)
    {
        HashSet<string> desejados = Desejados(evento, enderecos);
        return desejados.SetEquals(Lista(evento).Where(item => !Protegido(item))
            .Select(item => LeituraDoEvento.Texto(item, "email")).OfType<string>());
    }

    public static object Montar(JsonNode? evento, IReadOnlyCollection<string> enderecos)
    {
        HashSet<string> desejados = Desejados(evento, enderecos);
        var convidados = new JsonArray();
        foreach (JsonNode? item in Lista(evento))
        {
            string? email = LeituraDoEvento.Texto(item, "email");
            if (Protegido(item) || (email is not null && desejados.Remove(email))) convidados.Add(item?.DeepClone());
        }
        foreach (string email in enderecos)
            if (desejados.Remove(email)) convidados.Add(new JsonObject { ["email"] = email });
        return new { attendees = convidados, guestsCanSeeOtherGuests = false, guestsCanInviteOthers = false, guestsCanModify = false };
    }

    private static HashSet<string> Desejados(JsonNode? evento, IReadOnlyCollection<string> enderecos)
    {
        var desejados = new HashSet<string>(enderecos, StringComparer.OrdinalIgnoreCase);
        foreach (JsonNode? item in Lista(evento).Where(Protegido))
        {
            string? email = LeituraDoEvento.Texto(item, "email");
            if (email is not null) desejados.Remove(email);
        }
        return desejados;
    }

    private static JsonArray Lista(JsonNode? evento) =>
        LeituraDoEvento.Campo(evento, "attendees") is JsonArray lista ? lista : [];

    private static bool Protegido(JsonNode? item) =>
        LeituraDoEvento.Campo(item, "organizer")?.GetValue<bool>() == true ||
        LeituraDoEvento.Campo(item, "self")?.GetValue<bool>() == true;
}
