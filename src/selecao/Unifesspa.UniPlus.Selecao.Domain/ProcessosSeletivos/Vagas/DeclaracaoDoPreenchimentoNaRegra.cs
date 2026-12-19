namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using System.Collections.ObjectModel;
using System.Text.Json;

public sealed record LinhaDoQuadroDeRemanejamento(string ModalidadeCodigo, IReadOnlyList<string> Destinos);

public static class DeclaracaoDoPreenchimentoNaRegra
{
    public static IReadOnlyList<string>? OrdemDeOcupacao(JsonElement declaracao) =>
        LerLista(declaracao, "ordem_de_ocupacao");

    public static IReadOnlyList<LinhaDoQuadroDeRemanejamento>? QuadroDeRemanejamento(JsonElement declaracao)
    {
        if (declaracao.ValueKind != JsonValueKind.Object || !declaracao.TryGetProperty("quadro_de_remanejamento", out JsonElement quadro)
            || quadro.ValueKind != JsonValueKind.Array)
            return null;
        var linhas = new List<LinhaDoQuadroDeRemanejamento>();
        foreach (JsonElement item in quadro.EnumerateArray())
        {
            LinhaDoQuadroDeRemanejamento? linha = LerLinha(item);
            if (linha is null)
                return null;
            linhas.Add(linha);
        }
        return linhas.AsReadOnly();
    }

    private static LinhaDoQuadroDeRemanejamento? LerLinha(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("modalidade", out JsonElement modalidade)
            || modalidade.ValueKind != JsonValueKind.String)
            return null;
        ReadOnlyCollection<string>? destinos = LerLista(item, "destinos");
        if (item.TryGetProperty("destinos", out _) && destinos is null)
            return null;
        return new(modalidade.GetString()!, destinos ?? (IReadOnlyList<string>)[]);
    }

    private static ReadOnlyCollection<string>? LerLista(JsonElement objeto, string propriedade)
    {
        if (objeto.ValueKind != JsonValueKind.Object || !objeto.TryGetProperty(propriedade, out JsonElement lista)
            || lista.ValueKind != JsonValueKind.Array || lista.EnumerateArray().Any(static item => item.ValueKind != JsonValueKind.String))
            return null;
        return Array.AsReadOnly(lista.EnumerateArray().Select(static item => item.GetString()!).ToArray());
    }
}
