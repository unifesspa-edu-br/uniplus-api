namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

internal static class ImpedimentoDeQuemAvaliouNoEnvelope
{
    internal const string Chave = "impedeQuemAvaliouDeJulgarORecurso";

    internal static void Escrever(JsonObject item, bool impede) => item[Chave] = impede ? true : null;

    internal static bool Ler(LeitorEnvelope leitor, JsonObject item, string path)
    {
        if (leitor.Falhou || item[Chave] is null) return false;
        bool valor = leitor.Booleano(item, Chave, path);
        return leitor.Falhou || valor ? valor : leitor.Malformado<bool>($"{path}.{Chave}", "esperado true ou null.");
    }
}
