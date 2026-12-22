namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Retira de todas as bancas o critério de atribuição do recurso, que as versões até a 0.0.66 não escreviam.</summary>
internal static class CriterioDoRecursoNasBancasDoEnvelope
{
    internal static void Retirar(JsonNode? no)
    {
        if (no is JsonObject objeto)
        {
            objeto.Remove(DistribuicaoDaBancaNoEnvelope.ChaveDoCriterio);
            objeto.ToList().ForEach(static campo => Retirar(campo.Value));
        }
        else if (no is JsonArray lista)
        {
            lista.ToList().ForEach(Retirar);
        }
    }
}
