namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ModelosDeDocumento;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>
/// O envelope canônico de referência, com o documento do edital e a exigência que oferece modelo
/// apontando os documentos semeados — a forma exata que a publicação congela.
/// </summary>
internal static class EnvelopeDeReferenciaComModelo
{
    public static byte[] Montar(
        string identificador, Guid editalId, string hashDoEdital, IReadOnlyList<AnexoDoEdital>? anexos = null)
    {
        JsonObject envelope = (JsonObject)JsonNode.Parse(EnvelopeDeReferencia.CanonicalizarReferencia().Bytes)!;
        envelope["identificadorLegivel"] = identificador;
        envelope["identidadesUnidade"]!["administradora"]!["identificadorNoEnderecoWeb"] = AcervoPublicoDeTeste.UnidadeDoEnvelope;
        envelope["hashesEdital"] = HashesDoEdital(editalId, hashDoEdital, anexos ?? []);

        return Encoding.UTF8.GetBytes(envelope.ToJsonString());
    }

    private static JsonObject HashesDoEdital(Guid editalId, string hashDoEdital, IReadOnlyList<AnexoDoEdital> anexos) => new()
    {
        ["documentoEditalId"] = editalId,
        ["hashSha256"] = hashDoEdital,
        ["anexos"] = new JsonArray([.. anexos.Select(static a => (JsonNode)new JsonObject
        {
            ["anexoId"] = a.Id,
            ["documentoId"] = a.DocumentoId,
            ["nomeArquivo"] = a.NomeArquivo,
            ["tipoDeMidia"] = a.TipoDeMidia,
            ["tamanhoBytes"] = a.TamanhoBytes,
            ["hashSha256"] = a.HashSha256,
        })]),
    };

}
