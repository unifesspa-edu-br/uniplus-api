namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Acrescenta, a um envelope escrito antes da distribuição dos cadastros, as duas chaves que a versão atual exige em cada banca, com null por ausência.</summary>
internal static class EnvelopeComAsChavesDaDistribuicao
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
            AcrescentarNasBancas(nome, filho);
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

    private static void AcrescentarNasBancas(string nome, JsonNode? filho)
    {
        if (nome is not ("bancasRequeridas" or "bancas") || filho is not JsonArray bancas)
        {
            return;
        }

        foreach (JsonObject banca in bancas.OfType<JsonObject>())
        {
            foreach (string chave in ChavesDaBancaNoEnvelope.ChavesDaDistribuicao)
            {
                banca[chave] = null;
            }
        }
    }
}
