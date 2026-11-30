namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Globalization;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class SerializacaoDaReferenciaTemporal
{
    internal static JsonObject Serializar(ReferenciaTemporalFatos referencia)
    {
        JsonObject objeto = new() { ["tipo"] = referencia.Tipo.Codigo(), ["data"] = referencia.Data?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ["faseId"] = referencia.FaseId };
        ContextoDosRotulos.Acrescentar(objeto, "tipo", (ReferenciaTipo?)referencia.Tipo);
        return objeto;
    }
}
