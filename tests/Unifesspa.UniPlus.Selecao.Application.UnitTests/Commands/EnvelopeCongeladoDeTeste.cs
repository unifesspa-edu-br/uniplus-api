namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text;
using System.Text.Json.Nodes;

/// <summary>
/// O envelope congelado da versão vigente nos testes de retificação: a retificação lê dele os anexos que herda, e a
/// divulgação do certame lê dele os blocos públicos.
/// </summary>
internal static class EnvelopeCongeladoDeTeste
{
    public static byte[] SemAnexos() => TestSupport.EnvelopeProjetavelDeTeste.Bytes;

    public static byte[] EnvelopeComAnexos(bool repetidos)
    {
        JsonNode envelope = JsonNode.Parse(SemAnexos())!;
        JsonArray anexos = envelope["hashesEdital"]!["anexos"]!.AsArray();
        for (int i = 0; i < 2; i++)
        {
            anexos.Add(AnexoDoEnvelope(i == 0 || repetidos ? "quadro.pdf" : "cronograma.pdf"));
        }

        return Encoding.UTF8.GetBytes(envelope.ToJsonString());
    }

    private static JsonObject AnexoDoEnvelope(string nome) => new()
    {
        ["anexoId"] = Guid.NewGuid(),
        ["documentoId"] = Guid.NewGuid(),
        ["nomeArquivo"] = nome,
        ["tipoDeMidia"] = "application/pdf",
        ["tamanhoBytes"] = 10,
        ["hashSha256"] = new string('a', 64)
    };
}
