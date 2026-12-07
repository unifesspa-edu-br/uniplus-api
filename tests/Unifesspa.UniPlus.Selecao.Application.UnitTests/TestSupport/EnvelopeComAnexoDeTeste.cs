namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.ArquivosEnviados;

internal static class EnvelopeComAnexoDeTeste
{
    public static byte[] EnvelopeComAnexo(Guid anexoId, Guid documentoId)
    {
        JsonObject envelope = new()
        {
            ["hashesEdital"] = new JsonObject
            {
                ["anexos"] = new JsonArray(AnexoDoEnvelope(anexoId, documentoId)),
            },
        };
        return System.Text.Encoding.UTF8.GetBytes(envelope.ToJsonString());
    }

    private static JsonObject AnexoDoEnvelope(Guid anexoId, Guid documentoId) => new()
    {
        ["anexoId"] = anexoId,
        ["documentoId"] = documentoId,
        ["nomeArquivo"] = "Cronograma.pdf",
        ["tipoDeMidia"] = TiposDeMidiaDeArquivo.Pdf,
        ["tamanhoBytes"] = 777,
        ["hashSha256"] = new string('a', 64),
    };
}
