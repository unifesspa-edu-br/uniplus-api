namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

/// <summary>
/// A forma da sessão e a liberação da declaração de participação como o documento as escreve. O envelope as guarda em chaves
/// próprias, sempre presentes na versão que as conhece; aqui viram os blocos do documento, e a banca que não as declara fica
/// sem eles.
/// </summary>
internal static class DeclaracoesDaBancaNaExportacao
{
    private static readonly string[] ChavesDoEnvelope =
        ["formaDaSessao", "localDaSessao", "enderecoInstitucionalDaSessao", "dataDeLiberacaoDaDeclaracao"];

    internal static void Aninhar(JsonObject copia, JsonObject banca)
    {
        foreach (string chave in ChavesDoEnvelope)
        {
            copia.Remove(chave);
        }

        if (banca["formaDaSessao"] is { } forma)
        {
            copia["formaDaSessao"] = Sessao(banca, forma);
        }

        if (banca["dataDeLiberacaoDaDeclaracao"] is { } data)
        {
            copia["declaracaoDeParticipacao"] = new JsonObject { ["liberacao"] = new JsonObject { ["data"] = data.DeepClone() } };
        }
    }

    private static JsonObject Sessao(JsonObject banca, JsonNode forma)
    {
        JsonObject sessao = new() { ["forma"] = forma.DeepClone() };
        ProjecaoDeParte.Transferir(sessao, "formaRotulo", banca["contexto"]?["formaDaSessaoRotulo"]);
        ProjecaoDeParte.Transferir(sessao, "local", banca["localDaSessao"]);
        ProjecaoDeParte.Transferir(sessao, "enderecoInstitucional", banca["enderecoInstitucionalDaSessao"]);

        return sessao;
    }
}
