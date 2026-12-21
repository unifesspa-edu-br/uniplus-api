namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using LinhaDoPredicado = (int Clausula, string Dado, Unifesspa.UniPlus.Regras.Enums.Operador Operador, System.Text.Json.JsonElement Valor);

/// <summary>
/// Os itens de conferência da banca, pela posição declarada: cada um com a chave e o texto. A banca
/// sem itens leva a lista vazia.
/// </summary>
internal static class ItensDeConferenciaNoEnvelope
{
    internal const string Chave = "itensDeConferencia";

    private static readonly string[] ChavesDoItem = ["chave", "texto", "condicoes"];

    internal static void Escrever(JsonObject banca, IEnumerable<ItemDeConferencia> itens) =>
        banca[Chave] = new JsonArray([.. OrdemDaConfiguracao.ItensDeConferencia(itens).Select(static item => (JsonNode)EscreverItem(item))]);

    internal static IReadOnlyList<ItemDeConferencia> Ler(LeitorEnvelope leitor, JsonObject banca, string path)
    {
        JsonArray array = leitor.Array(banca, Chave, path);
        List<ItemDeConferencia> itens = [];
        for (int indice = 0; !leitor.Falhou && indice < array.Count; indice++)
        {
            itens.Add(LerItem(leitor, leitor.ItemObjeto(array, indice, $"{path}.{Chave}"), $"{path}.{Chave}[{indice}]", indice + 1));
        }

        if (!leitor.Falhou)
        {
            ChavesNoEnvelope.ExigirUnicas(leitor, itens.Select(static item => item.Chave), $"{path}.{Chave}");
        }

        return leitor.Falhou ? [] : itens;
    }

    private static JsonObject EscreverItem(ItemDeConferencia item) =>
        new()
        {
            ["chave"] = item.Chave.Valor,
            ["texto"] = HashCanonicalComputer.NormalizeNfc(item.Texto),
            ["condicoes"] = item.Predicado is { } predicado ? SerializacaoDosPredicados.SerializarNaOrdem(predicado) : null
        };

    private static ItemDeConferencia LerItem(LeitorEnvelope leitor, JsonObject objeto, string path, int posicao)
    {
        leitor.ExigirChaves(objeto, path, VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(leitor.SchemaVersion) ? ChavesDoItem : ["chave", "texto"]);
        ChaveLocal chave = ChavesNoEnvelope.Ler(leitor, objeto, path);
        string texto = leitor.TextoNaoVazio(objeto, "texto", path, LimitesDoEnvelope.TextoDoItemDeConferencia);
        PredicadoDnf? condicoes = LerCondicoes(leitor, objeto, path);

        return leitor.Falhou ? null! : ItemDeConferencia.Criar(chave, texto, posicao, condicoes);
    }

    internal static PredicadoDnf? LerCondicoes(LeitorEnvelope leitor, JsonObject objeto, string path, string chave = "condicoes")
    {
        if (leitor.Falhou || objeto[chave] is null) return null;
        if (objeto[chave] is JsonArray { Count: 0 }) return PredicadoDnf.SemClausula;
        IReadOnlyList<LinhaDoPredicado> linhas = LeituraDasCondicoes.LerDnf(leitor, objeto, chave, path);
        if (leitor.Falhou) return null;
        if (linhas.Any(static linha => !ValorDaCondicaoNoEnvelope.Representavel(linha.Valor)))
            return leitor.Malformado<PredicadoDnf?>($"{path}.{chave}", "o valor deve ser um inteiro, texto, booleano ou lista de textos.");
        Result<List<(int Clausula, CondicaoDnf Condicao)>> lidas = LeituraDasCondicoes.CondicoesDasLinhas(linhas);
        if (lidas.IsFailure) return leitor.Propagar<PredicadoDnf?>(lidas.Errors, $"{path}.{chave}");
        Result<PredicadoDnf> predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(lidas.Value!);
        return predicado.IsFailure ? leitor.Propagar<PredicadoDnf?>(predicado.Error!) : predicado.Value;
    }

}
