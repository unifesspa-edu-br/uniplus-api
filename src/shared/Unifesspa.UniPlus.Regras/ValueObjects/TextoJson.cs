namespace Unifesspa.UniPlus.Regras.ValueObjects;

using System.Text.Json;

public static class TextoJson
{
    public static bool TentarLer(JsonElement elemento, out string? texto)
    {
        try
        {
            texto = elemento.GetString();
            return true;
        }
        catch (InvalidOperationException)
        {
            texto = null;
            return false;
        }
    }
}
