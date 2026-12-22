namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Acha, no documento enviado, a posição de cada alternativa e de cada comparação de uma condição. A condição vale igual em qualquer
/// ordem, e o documento pode trazê-la em ordem diferente da gravada.
/// </summary>
internal static class CondicoesNoDocumentoEnviado
{
    internal static IEnumerable<(string Lista, IReadOnlyList<int>? Posicoes)> Listas(
        string lista, PredicadoDnf? predicado, IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? enviadas) =>
        Listas(lista, [.. (predicado?.Clausulas ?? []).Select(static clausula => (IReadOnlyList<Comparacao>)[.. clausula.Condicoes.Select(De)])], enviadas);

    /// <summary>As posições das alternativas, em <paramref name="lista"/>, e as das comparações de cada uma, em <c>lista[n]</c>.</summary>
    internal static IEnumerable<(string Lista, IReadOnlyList<int>? Posicoes)> Listas(
        string lista, IReadOnlyList<IReadOnlyList<Comparacao>> gravadas, IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? enviadas)
    {
        IReadOnlyList<Comparacao>[] doDocumento = [.. (enviadas ?? []).Select(static alternativa => (IReadOnlyList<Comparacao>)[.. alternativa.Select(De)])];
        IReadOnlyList<int>? alternativas = PartesNoDocumentoEnviado.Posicoes(
            gravadas, Enumerable.Range(0, doDocumento.Length), static posicao => posicao, (gravada, posicao) => MesmasComparacoes(gravada, doDocumento[posicao]));
        return alternativas is null
            ? []
            : [(lista, alternativas), .. gravadas.Select((gravada, indice) => ($"{lista}[{indice}]", PosicoesDasComparacoes(gravada, doDocumento[alternativas[indice]])))];
    }

    internal static bool MesmaCondicao(PredicadoDnf? predicado, IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? enviadas) =>
        (predicado?.Clausulas.Count ?? 0) == (enviadas?.Count ?? 0) && (predicado is null || Listas(string.Empty, predicado, enviadas).Any());

    private static bool MesmasComparacoes(IReadOnlyList<Comparacao> gravada, IReadOnlyList<Comparacao> enviada) =>
        PartesNoDocumentoEnviado.MesmasPartes(gravada, enviada, static (uma, outra) => uma == outra);

    private static IReadOnlyList<int>? PosicoesDasComparacoes(IReadOnlyList<Comparacao> gravada, IReadOnlyList<Comparacao> enviada) =>
        PartesNoDocumentoEnviado.Posicoes(gravada, Enumerable.Range(0, enviada.Count), static posicao => posicao, (comparacao, posicao) => comparacao == enviada[posicao]);

    internal static Comparacao Da(string dado, Operador operador, JsonElement valor) => new(dado, operador.Codigo(), Texto(valor));

    private static Comparacao De(CondicaoDnf condicao) => Da(condicao.Dado, condicao.Operador, condicao.Valor);

    private static Comparacao De(CondicaoSobreDadoNoDocumento condicao) =>
        new(condicao.CodigoDoDado?.Trim() ?? string.Empty, condicao.Operador ?? string.Empty, condicao.Valor is { } valor ? Texto(valor) : string.Empty);

    // Os valores de uma lista também valem em qualquer ordem.
    private static string Texto(JsonElement valor) => valor.ValueKind == JsonValueKind.Array
        ? string.Join('\n', valor.EnumerateArray().Select(static item => item.ToString()).Order(StringComparer.Ordinal))
        : valor.ToString();

    /// <summary>Uma comparação da condição, com o valor escrito de modo que a ordem dos itens não conte.</summary>
    internal sealed record Comparacao(string Dado, string Operador, string Valor);
}
