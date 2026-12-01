namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

internal static class LeituraDosDonosDosDadosCalculados
{
    internal static IReadOnlyList<FormulariosDonosDosDadosCalculados.DonoDoDado> Ler(LeitorEnvelope leitor, JsonObject payload)
    {
        if (leitor.Falhou)
        {
            return [];
        }

        JsonObject bloco = leitor.Objeto(payload, "documentosExigidos", "$");
        JsonArray array = leitor.Array(bloco, "donosDosDadosCalculados", "documentosExigidos");
        return leitor.Falhou ? [] : LerItens(leitor, array);
    }

    private static List<FormulariosDonosDosDadosCalculados.DonoDoDado> LerItens(LeitorEnvelope leitor, JsonArray array)
    {
        List<FormulariosDonosDosDadosCalculados.DonoDoDado> donos = [];
        for (int i = 0; i < array.Count && !leitor.Falhou; i++)
        {
            string path = $"documentosExigidos.donosDosDadosCalculados[{i}]";
            JsonObject item = leitor.ItemObjeto(array, i, "documentosExigidos.donosDosDadosCalculados");
            leitor.ExigirChaves(item, path, "dado", "formulario");
            donos.Add(new(leitor.TextoNaoVazio(item, "dado", path), leitor.TextoNaoVazio(item, "formulario", path)));
        }

        return donos;
    }
}
