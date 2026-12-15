namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

internal static class ImpedimentoDeQuemAvaliouNoEnvelope
{
    internal const string Chave = "impedeQuemAvaliouDeJulgarORecurso";

    internal static void Escrever(JsonObject item, bool? impede) => item[Chave] = impede;

    internal static bool? Ler(LeitorEnvelope leitor, JsonObject item, string path) =>
        leitor.Falhou || item[Chave] is null ? null : leitor.Booleano(item, Chave, path);
}
