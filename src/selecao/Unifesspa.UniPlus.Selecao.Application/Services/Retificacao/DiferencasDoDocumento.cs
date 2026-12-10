namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using System.Text.Json.Nodes;

using DocumentoDaConfiguracao;

using Domain.ProcessosSeletivos.Retificacao;

/// <summary>
/// As diferenças entre o documento da versão base e o enviado, ambos já sem os campos só de leitura. As partes de lista com
/// chave se casam pela chave, nunca pela posição; as demais listas se comparam posição a posição, e o valor que difere em
/// qualquer ponto é uma diferença. A forma de cada ponto vem do esquema do documento, e nenhum campo é citado aqui.
/// </summary>
internal sealed class DiferencasDoDocumento(PartesJaPublicadas publicadas)
{
    private const string NomeDaChave = "chave";

    public static AlteracoesDoDocumento Entre(JsonObject daBase, JsonObject enviado, FormaDoNo forma, PartesJaPublicadas publicadas) =>
        new([.. new DiferencasDoDocumento(publicadas).Comparar(daBase, enviado, forma, LugarNoDocumento.Raiz)]);

    private IEnumerable<AlteracoesDoDocumento.Alteracao> Comparar(JsonNode? daBase, JsonNode? enviado, FormaDoNo? forma, LugarNoDocumento lugar) =>
        (daBase, enviado) switch
        {
            (JsonObject objetoDaBase, JsonObject objetoEnviado) => Objetos(objetoDaBase, objetoEnviado, forma, lugar),
            (JsonArray listaDaBase, JsonArray listaEnviada) => Listas(listaDaBase, listaEnviada, forma?.Itens, lugar),
            _ => JsonNode.DeepEquals(daBase, enviado) ? [] : [lugar.ValorAlterado()],
        };

    private IEnumerable<AlteracoesDoDocumento.Alteracao> Objetos(JsonObject daBase, JsonObject enviado, FormaDoNo? forma, LugarNoDocumento lugar) =>
        enviado.Select(static propriedade => propriedade.Key)
            .Union(daBase.Select(static propriedade => propriedade.Key), StringComparer.Ordinal)
            .SelectMany(nome => Comparar(daBase[nome], enviado[nome], forma?.Propriedades.GetValueOrDefault(nome), lugar.Em(nome)));

    private IEnumerable<AlteracoesDoDocumento.Alteracao> Listas(JsonArray daBase, JsonArray enviada, FormaDoNo? itens, LugarNoDocumento lugar) =>
        itens?.Parte is null
            ? PorPosicao(daBase, enviada, itens, lugar)
            : PorChave(daBase, enviada, itens, lugar);

    private IEnumerable<AlteracoesDoDocumento.Alteracao> PorPosicao(JsonArray daBase, JsonArray enviada, FormaDoNo? itens, LugarNoDocumento lugar) =>
        Enumerable.Range(0, Math.Max(daBase.Count, enviada.Count))
            .SelectMany(posicao => NaPosicao(posicao, daBase, enviada, itens, lugar));

    private IEnumerable<AlteracoesDoDocumento.Alteracao> NaPosicao(
        int posicao, JsonArray daBase, JsonArray enviada, FormaDoNo? itens, LugarNoDocumento lugar)
    {
        if (posicao >= enviada.Count)
        {
            return [lugar.Chave is null ? lugar.ParteAlterada(lugar.Ponteiro, null, TipoDaAlteracao.ParteRetirada) : lugar.ValorAlterado()];
        }

        return posicao >= daBase.Count
            ? [lugar.Chave is null ? lugar.ParteAlterada(lugar.NaPosicao(posicao).Ponteiro, null, TipoDaAlteracao.ParteIncluida) : lugar.NaPosicao(posicao).ValorAlterado()]
            : Comparar(daBase[posicao], enviada[posicao], itens, lugar.NaPosicao(posicao));
    }

    private IEnumerable<AlteracoesDoDocumento.Alteracao> PorChave(JsonArray daBase, JsonArray enviada, FormaDoNo itens, LugarNoDocumento lugar)
    {
        Dictionary<string, JsonNode?> basePorChave = PartesPorChave(daBase);
        List<(int Posicao, string Chave, JsonNode? Parte)> enviadas = [.. PartesNaOrdem(enviada)];
        HashSet<string> chavesEnviadas = [.. enviadas.Select(static parte => parte.Chave)];

        return
        [
            .. enviadas.SelectMany(parte => DaParteEnviada(parte.Posicao, parte.Chave, parte.Parte, basePorChave, itens, lugar)),
            .. basePorChave.Keys.Where(chave => !chavesEnviadas.Contains(chave)).Select(chave => lugar.ParteAlterada(lugar.Ponteiro, chave, TipoDaAlteracao.ParteRetirada)),
            .. ReordenacaoDasPartesMantidas(basePorChave.Keys, enviadas.Select(static parte => parte.Chave), lugar),
        ];
    }

    private IEnumerable<AlteracoesDoDocumento.Alteracao> DaParteEnviada(
        int posicao, string chave, JsonNode? parte, Dictionary<string, JsonNode?> basePorChave, FormaDoNo itens, LugarNoDocumento lugar)
    {
        LugarNoDocumento naParte = lugar.NaParte(posicao, chave);

        return basePorChave.TryGetValue(chave, out JsonNode? existente)
            ? Comparar(existente, parte, itens, naParte)
            : [lugar.ParteAlterada(naParte.Ponteiro, chave, TipoDaAlteracao.ParteIncluida),
                .. (publicadas.Obter(lugar.Ponteiro, chave) is JsonNode anterior ? Comparar(anterior, parte, itens, naParte) : [])];
    }

    // A reordenação das partes que continuam muda a ordem do documento, e a posição é o que o documento escreve.
    private static IEnumerable<AlteracoesDoDocumento.Alteracao> ReordenacaoDasPartesMantidas(
        IEnumerable<string> chavesDaBase, IEnumerable<string> chavesEnviadas, LugarNoDocumento lugar)
    {
        HashSet<string> daBase = [.. chavesDaBase];
        HashSet<string> enviadas = [.. chavesEnviadas];
        IEnumerable<string> ordemDaBase = chavesDaBase.Where(enviadas.Contains);
        IEnumerable<string> ordemEnviada = chavesEnviadas.Where(daBase.Contains);

        return ordemDaBase.SequenceEqual(ordemEnviada, StringComparer.Ordinal) ? [] : [lugar.ParteAlterada(lugar.Ponteiro, null, TipoDaAlteracao.OrdemAlterada)];
    }

    private static Dictionary<string, JsonNode?> PartesPorChave(JsonArray lista) =>
        PartesNaOrdem(lista).GroupBy(static parte => parte.Chave, StringComparer.Ordinal)
            .ToDictionary(static grupo => grupo.Key, static grupo => grupo.First().Parte, StringComparer.Ordinal);

    // A parte sem chave é recusada pelo esquema antes da comparação.
    private static IEnumerable<(int Posicao, string Chave, JsonNode? Parte)> PartesNaOrdem(JsonArray lista) =>
        lista.Select(static (parte, posicao) => (Posicao: posicao, Chave: ChaveDa(parte), Parte: parte))
            .Where(static parte => parte.Chave is not null)
            .Select(static parte => (parte.Posicao, parte.Chave!, parte.Parte));

    private static string? ChaveDa(JsonNode? parte) =>
        parte is JsonObject objeto && objeto[NomeDaChave] is JsonValue valor && valor.TryGetValue(out string? chave) ? chave : null;
}
