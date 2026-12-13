namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Acrescenta, a um envelope escrito antes dessas declarações, as chaves da distribuição dos cadastros, da sessão e da liberação da declaração em cada banca, as da faixa e do vice em cada regra de deliberação a da regra de divisão de votos em cada etapa e a da forma de abertura nos parâmetros de cada recurso, que a versão atual exige, com null por ausência.</summary>
internal static class EnvelopeDaVersaoAtualComDeclaracoesOpcionaisNulas
{
    internal static byte[] De(byte[] envelope)
    {
        JsonNode raiz = JsonNode.Parse(envelope)!;
        Acrescentar(raiz);

        return PerfilCanonicoV1.Instancia.Serializar((JsonObject)raiz);
    }

    private static void Acrescentar(JsonNode? no)
    {
        switch (no)
        {
            case JsonObject objeto:
                AcrescentarNoObjeto(objeto);
                break;
            case JsonArray lista:
                AcrescentarNaLista(lista);
                break;
        }
    }

    private static void AcrescentarNoObjeto(JsonObject objeto)
    {
        foreach ((string nome, JsonNode? filho) in objeto.ToArray())
        {
            AcrescentarNasEtapas(nome, filho);
            AcrescentarNasBancas(nome, filho);
            AcrescentarNaRegra(nome, filho);
            AcrescentarNosParametrosDoRecurso(nome, filho);
            Acrescentar(filho);
        }
    }

    private static void AcrescentarNaLista(JsonArray lista)
    {
        foreach (JsonNode? item in lista)
        {
            Acrescentar(item);
        }
    }

    private static void AcrescentarNaRegra(string nome, JsonNode? filho)
    {
        if (nome != "regraDeDeliberacao" || filho is not JsonObject regra)
        {
            return;
        }

        foreach (string chave in ComposicaoDaRegraNoEnvelope.Chaves)
        {
            regra[chave] = null;
        }
    }

    private static void AcrescentarNosParametrosDoRecurso(string nome, JsonNode? filho)
    {
        if (nome == "parametros" && filho is JsonObject parametros && parametros.ContainsKey("guardaDaVaga"))
        {
            parametros[FormaDeAberturaDoRecursoNoEnvelope.Chave] = null;
        }
    }

    private static void AcrescentarNasEtapas(string nome, JsonNode? filho)
    {
        if (nome != "etapas" || filho is not JsonArray etapas)
        {
            return;
        }

        foreach (JsonObject etapa in etapas.OfType<JsonObject>())
        {
            etapa[RegraDeDivisaoDeVotosNoEnvelope.Chave] = null;
        }
    }

    private static void AcrescentarNasBancas(string nome, JsonNode? filho)
    {
        if (nome is not ("bancasRequeridas" or "bancas") || filho is not JsonArray bancas)
        {
            return;
        }

        foreach (JsonObject banca in bancas.OfType<JsonObject>())
        {
            foreach (string chave in ChavesDaBancaNoEnvelope.ChavesDaDistribuicao.Concat(SessaoELiberacaoDaBancaNoEnvelope.Chaves))
            {
                banca[chave] = null;
            }
        }
    }
}
