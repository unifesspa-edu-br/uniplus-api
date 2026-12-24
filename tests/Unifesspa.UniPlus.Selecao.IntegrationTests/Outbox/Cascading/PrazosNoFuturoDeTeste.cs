namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Text.Json.Nodes;

/// <summary>Leva as fases e os formulários do documento para o futuro, porque a retificação não inclui parte em fase concluída.</summary>
internal static class PrazosNoFuturoDeTeste
{
    internal static void Aplicar(JsonObject documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        foreach (JsonNode? fase in documento["cronograma"]!["fases"]!.AsArray())
        {
            Projetar(fase!, "inicio", "fim");
        }

        foreach (JsonNode? formulario in documento["formularios"]!.AsArray())
        {
            Projetar(formulario!, "inicioDoEnvio", "fimDoEnvio");
        }
    }

    private static void Projetar(JsonNode parte, string inicio, string fim)
    {
        foreach (string campo in new[] { inicio, fim }.Where(campo => parte[campo] is not null))
        {
            parte[campo] = DateTimeOffset.Parse(parte[campo]!.GetValue<string>(), CultureInfo.InvariantCulture).AddYears(20).ToUniversalTime()
                .ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);
        }
    }
}
