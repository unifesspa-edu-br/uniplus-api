namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

internal static class ComparacaoDaConfiguracaoExportada
{
    internal static string? Divergencia(JsonObject enviado, JsonObject exportado)
    {
        string? vazio = ProcurarVazios(exportado, "$");
        if (vazio is not null) return vazio;
        JsonObject esperado = enviado.DeepClone().AsObject();
        JsonObject atual = exportado.DeepClone().AsObject();
        NormalizacaoDoDocumento normalizacao = new(new EsquemaDoDocumentoDaConfiguracao().Forma);
        normalizacao.ParaComparar(esperado);
        normalizacao.ParaComparar(atual);
        esperado.Remove("versao");
        return Comparar(esperado, atual, "$", "");
    }

    private static string? Comparar(JsonNode? esperado, JsonNode? atual, string caminho, string propriedade)
    {
        if (esperado is JsonObject objeto && atual is JsonObject outro)
            return CompararObjetos(objeto, outro, caminho);
        if (esperado is JsonArray lista && atual is JsonArray outra)
            return CompararListas(lista, outra, caminho, propriedade);
        return JsonNode.DeepEquals(esperado, atual) ? null : caminho;
    }

    private static string? CompararObjetos(JsonObject esperado, JsonObject atual, string caminho)
    {
        foreach ((string nome, JsonNode? valor) in esperado)
        {
            string campo = $"{caminho}.{nome}";
            if (!atual.TryGetPropertyValue(nome, out JsonNode? encontrado)) return campo;
            string? divergencia = Comparar(valor, encontrado, campo, nome);
            if (divergencia is not null) return divergencia;
        }
        return null;
    }

    private static string? CompararListas(JsonArray esperado, JsonArray atual, string caminho, string propriedade)
    {
        if (propriedade == "quadroDeRemanejamento" && esperado.Count != atual.Count) return caminho;
        if (propriedade == "quadroDeRemanejamento") return CompararQuadro(esperado, atual, caminho);
        if (!TemOrdem(caminho, propriedade))
            return CompararSemOrdem(esperado, atual, caminho);
        if (esperado.Count != atual.Count) return caminho;
        for (int indice = 0; indice < esperado.Count; indice++)
        {
            string? divergencia = Comparar(esperado[indice], atual[indice], $"{caminho}[{indice}]", propriedade);
            if (divergencia is not null) return divergencia;
        }
        return null;
    }

    private static string? CompararSemOrdem(JsonArray esperado, JsonArray atual, string caminho)
    {
        int ausente = 0;
        bool corresponde = Corresponde(esperado, atual, caminho, 0, new bool[atual.Count], ref ausente);
        return !corresponde ? $"{caminho}[{ausente}]" : esperado.Count == atual.Count ? null : caminho;
    }

    private static string? CompararQuadro(JsonArray esperado, JsonArray atual, string caminho)
    {
        for (int indice = 0; indice < esperado.Count; indice++)
        {
            JsonNode? linha = esperado[indice];
            JsonNode? encontrada = atual.FirstOrDefault(item => JsonNode.DeepEquals(item?["modalidadeCodigo"], linha?["modalidadeCodigo"]));
            string? divergencia = Comparar(linha, encontrada, $"{caminho}[{indice}]", "");
            if (divergencia is not null) return divergencia;
        }
        return null;
    }

    private static string? ProcurarVazios(JsonNode? no, string caminho) => no switch
    {
        JsonObject objeto => ProcurarVaziosNoObjeto(objeto, caminho),
        JsonArray lista => ProcurarVaziosNaLista(lista, caminho),
        _ => null,
    };

    private static string? ProcurarVaziosNoObjeto(JsonObject objeto, string caminho)
    {
        foreach ((string nome, JsonNode? valor) in objeto)
        {
            string campo = $"{caminho}.{nome}";
            if (valor is null or JsonArray { Count: 0 }) return campo;
            string? vazio = ProcurarVazios(valor, campo);
            if (vazio is not null) return vazio;
        }
        return null;
    }

    private static string? ProcurarVaziosNaLista(JsonArray lista, string caminho)
    {
        for (int indice = 0; indice < lista.Count; indice++)
        {
            string? vazio = ProcurarVazios(lista[indice], $"{caminho}[{indice}]");
            if (vazio is not null) return vazio;
        }
        return null;
    }

    private static bool Corresponde(JsonArray esperado, JsonArray atual, string caminho, int indice, bool[] usados, ref int ausente)
    {
        if (indice == esperado.Count) return true;
        ausente = Math.Max(ausente, indice);
        for (int candidato = 0; candidato < atual.Count; candidato++)
        {
            if (usados[candidato] || Comparar(esperado[indice], atual[candidato], $"{caminho}[{indice}]", "") is not null) continue;
            usados[candidato] = true;
            if (Corresponde(esperado, atual, caminho, indice + 1, usados, ref ausente)) return true;
            usados[candidato] = false;
        }
        return false;
    }

    private static bool TemOrdem(string caminho, string propriedade) => propriedade switch
    {
        "ordemDeOcupacao" or "criteriosDeDesempate" or "fases" or "etapas" or "formularios"
            or "paginas" or "termos" or "itens" or "grupos" or "subitens" or "regrasDeComprovacao"
            or "distribuicaoVagas" or "tiposDeficiencia" => true,
        "destinos" => caminho.Contains("quadroDeRemanejamento", StringComparison.Ordinal),
        "regras" => caminho.Contains("calculosDosDados", StringComparison.Ordinal),
        "opcoes" => caminho.Contains("opcoesDosDados", StringComparison.Ordinal),
        _ => false,
    };
}
