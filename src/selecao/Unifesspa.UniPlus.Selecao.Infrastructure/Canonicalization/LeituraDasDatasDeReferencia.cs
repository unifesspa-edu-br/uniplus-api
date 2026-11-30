namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;

internal static class LeituraDasDatasDeReferencia
{
    internal static IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> Ler(LeitorEnvelope leitor, JsonObject payload)
    {
        if (leitor.Falhou)
        {
            return [];
        }

        JsonObject bloco = leitor.Objeto(payload, "documentosExigidos", "$");
        JsonArray array = leitor.Array(bloco, "datasDeReferenciaDosDados", "documentosExigidos");
        return leitor.Falhou ? [] : LerItens(leitor, array);
    }

    private static List<DatasDeReferenciaDosDados.DataDoDado> LerItens(LeitorEnvelope leitor, JsonArray array)
    {
        List<DatasDeReferenciaDosDados.DataDoDado> datas = [];
        for (int i = 0; i < array.Count && !leitor.Falhou; i++)
        {
            string path = $"documentosExigidos.datasDeReferenciaDosDados[{i}]";
            JsonObject item = leitor.ItemObjeto(array, i, "documentosExigidos.datasDeReferenciaDosDados");
            leitor.ExigirChaves(item, path, "dado", "data", "faseDeOrigemId");
            datas.Add(new(leitor.TextoNaoVazio(item, "dado", path), leitor.Data(item, "data", path), leitor.IdentificadorOpcional(item, "faseDeOrigemId", path)));
        }

        return datas;
    }
}
