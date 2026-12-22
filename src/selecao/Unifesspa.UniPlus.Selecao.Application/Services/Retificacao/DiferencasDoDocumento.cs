namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using System.Text.Json.Nodes;

using DocumentoDaConfiguracao;

using Domain.ProcessosSeletivos.Retificacao;

/// <summary>
/// As diferenças entre o documento da versão base e o enviado, ambos já sem os campos só de leitura. As partes de lista com
/// identidade se casam por ela, nunca pela posição; as demais listas se comparam posição a posição, salvo as de
/// <see cref="ListasSemPosicaoNoRegistro"/>, em que a ordem não conta; e o valor que difere em qualquer ponto é uma diferença. A lista ausente vale como lista vazia, e o objeto ausente como objeto vazio quando só traz partes de lista, já que o vazio é ausência.
/// A forma de cada ponto vem do esquema do documento, e quais listas têm a ordem conferida vem do que o registro publicado grava.
/// </summary>
internal sealed class DiferencasDoDocumento(PartesJaPublicadas publicadas)
{
    public static AlteracoesDoDocumento Entre(JsonObject daBase, JsonObject enviado, FormaDoNo forma, PartesJaPublicadas publicadas) =>
        new([.. new DiferencasDoDocumento(publicadas).Comparar(daBase, enviado, forma, LugarNoDocumento.Raiz)]);

    private IEnumerable<AlteracoesDoDocumento.Alteracao> Comparar(JsonNode? daBase, JsonNode? enviado, FormaDoNo? forma, LugarNoDocumento lugar) =>
        (daBase, enviado) switch
        {
            (JsonObject objetoDaBase, JsonObject objetoEnviado) => Objetos(objetoDaBase, objetoEnviado, forma, lugar),
            (JsonArray listaDaBase, JsonArray listaEnviada) => Listas(listaDaBase, listaEnviada, forma?.Itens, lugar),
            (null, JsonObject or JsonArray) or (JsonObject or JsonArray, null) => ContraAusente(daBase, enviado, forma, lugar),
            _ => JsonNode.DeepEquals(daBase, enviado) ? [] : [lugar.ValorAlterado()],
        };

    // O vazio é ausência: a lista ou o objeto que falta de um lado se compara como vazio.
    private List<AlteracoesDoDocumento.Alteracao> ContraAusente(JsonNode? daBase, JsonNode? enviado, FormaDoNo? forma, LugarNoDocumento lugar)
    {
        List<AlteracoesDoDocumento.Alteracao> alteracoes = [.. Comparar(daBase ?? VazioComo(enviado), enviado ?? VazioComo(daBase), forma, lugar)];
        return daBase is JsonArray || enviado is JsonArray ? alteracoes : SoPartes(alteracoes, lugar);
    }

    private static JsonNode? VazioComo(JsonNode? outro) => outro is JsonArray ? new JsonArray() : new JsonObject();

    // O objeto que só carrega partes de lista (incluídas ou retiradas) e desapareceu por ficar vazio é a mesma coisa que o objeto com a lista vazia; com outro
    // conteúdo, o objeto inteiro é o que mudou.
    private static List<AlteracoesDoDocumento.Alteracao> SoPartes(IEnumerable<AlteracoesDoDocumento.Alteracao> alteracoes, LugarNoDocumento lugar)
    {
        List<AlteracoesDoDocumento.Alteracao> lidas = [.. alteracoes];
        return lidas.TrueForAll(static alteracao => alteracao.Chave is not null || alteracao.Tipo is TipoDaAlteracao.ParteIncluida or TipoDaAlteracao.ParteRetirada)
            ? lidas
            : [lugar.ValorAlterado()];
    }

    private IEnumerable<AlteracoesDoDocumento.Alteracao> Objetos(JsonObject daBase, JsonObject enviado, FormaDoNo? forma, LugarNoDocumento lugar) =>
        enviado.Select(static propriedade => propriedade.Key)
            .Union(daBase.Select(static propriedade => propriedade.Key), StringComparer.Ordinal)
            .SelectMany(nome => Comparar(daBase[nome], enviado[nome], forma?.Propriedades.GetValueOrDefault(nome), lugar.Em(nome)));

    private IEnumerable<AlteracoesDoDocumento.Alteracao> Listas(JsonArray daBase, JsonArray enviada, FormaDoNo? itens, LugarNoDocumento lugar) =>
        (itens?.PropriedadeIdentificadora, ListasSemPosicaoNoRegistro.Em(lugar.Ponteiro)) switch
        {
            (not null, var lista) => PorIdentidade(daBase, enviada, itens, lugar, lista),
            (null, null) => PorPosicao(daBase, enviada, itens, lugar),
            (null, { OrdemConferidaPor: { } grupo }) => PorGrupo(daBase, enviada, itens, lugar, grupo),
            (null, { } lista) => SemOrdem(daBase, enviada, itens, lugar, lista),
        };

    private IEnumerable<AlteracoesDoDocumento.Alteracao> SemOrdem(
        JsonArray daBase, JsonArray enviada, FormaDoNo? itens, LugarNoDocumento lugar, ListaSemPosicao lista) =>
        new ComparacaoDeListaSemOrdem(daBase, enviada, lista.Identidade)
            .Casar((posicaoDaBase, posicaoEnviada) => !Comparar(daBase[posicaoDaBase], enviada[posicaoEnviada], itens, lugar.NaPosicao(posicaoEnviada)).Any())
            .SelectMany(par => DoPar(par, daBase, enviada, itens, lugar));

    // Dentro do grupo a posição é gravada e continua conferida; entre grupos diferentes, não.
    private IEnumerable<AlteracoesDoDocumento.Alteracao> PorGrupo(
        JsonArray daBase, JsonArray enviada, FormaDoNo? itens, LugarNoDocumento lugar, string propriedadeDoGrupo)
    {
        ILookup<string?, int> gruposDaBase = PosicoesPorGrupo(daBase, propriedadeDoGrupo);
        ILookup<string?, int> gruposEnviados = PosicoesPorGrupo(enviada, propriedadeDoGrupo);
        return gruposEnviados.Select(static grupo => grupo.Key).Union(gruposDaBase.Select(static grupo => grupo.Key))
            .SelectMany(grupo => NaOrdem([.. gruposDaBase[grupo]], [.. gruposEnviados[grupo]]))
            .SelectMany(par => DoPar(par, daBase, enviada, itens, lugar));
    }

    private static ILookup<string?, int> PosicoesPorGrupo(JsonArray lista, string propriedadeDoGrupo) =>
        Enumerable.Range(0, lista.Count).ToLookup(posicao => IdentidadeDa(lista[posicao], propriedadeDoGrupo), StringComparer.Ordinal);

    private static IEnumerable<ParDeItens> NaOrdem(int[] daBase, int[] enviadas) =>
        Enumerable.Range(0, Math.Max(daBase.Length, enviadas.Length)).Select(indice => new ParDeItens(
            indice < daBase.Length ? daBase[indice] : null, indice < enviadas.Length ? enviadas[indice] : null));

    private IEnumerable<AlteracoesDoDocumento.Alteracao> PorPosicao(JsonArray daBase, JsonArray enviada, FormaDoNo? itens, LugarNoDocumento lugar) =>
        NaOrdem([.. Enumerable.Range(0, daBase.Count)], [.. Enumerable.Range(0, enviada.Count)])
            .SelectMany(par => DoPar(par, daBase, enviada, itens, lugar));

    private IEnumerable<AlteracoesDoDocumento.Alteracao> DoPar(
        ParDeItens par, JsonArray daBase, JsonArray enviada, FormaDoNo? itens, LugarNoDocumento lugar) => par switch
        {
            { Enviada: null } =>
                [lugar.Chave is null ? lugar.ParteAlterada(lugar.Ponteiro, null, TipoDaAlteracao.ParteRetirada) : lugar.ValorAlterado()],
            { DaBase: null, Enviada: { } posicao } =>
                [lugar.Chave is null ? lugar.ParteAlterada(lugar.NaPosicao(posicao).Ponteiro, null, TipoDaAlteracao.ParteIncluida) : lugar.NaPosicao(posicao).ValorAlterado()],
            { DaBase: { } posicaoDaBase, Enviada: { } posicao } => Comparar(daBase[posicaoDaBase], enviada[posicao], itens, lugar.NaPosicao(posicao)),
        };

    private IEnumerable<AlteracoesDoDocumento.Alteracao> PorIdentidade(
        JsonArray daBase, JsonArray enviada, FormaDoNo itens, LugarNoDocumento lugar, ListaSemPosicao? semPosicao)
    {
        Dictionary<string, JsonNode?> basePorIdentidade = PartesPorIdentidade(daBase, itens.PropriedadeIdentificadora!);
        List<(int Posicao, string Identidade, JsonNode? Parte)> enviadas = [.. PartesNaOrdem(enviada, itens.PropriedadeIdentificadora!)];
        HashSet<string> identidadesEnviadas = [.. enviadas.Select(static parte => parte.Identidade)];
        int ultimaMantida = enviadas.Where(parte => basePorIdentidade.ContainsKey(parte.Identidade))
            .Select(static parte => parte.Posicao).DefaultIfEmpty(-1).Max();

        return
        [
            .. enviadas.SelectMany(parte => DaParteEnviada(parte.Posicao, parte.Identidade, parte.Parte, basePorIdentidade, itens, lugar, ultimaMantida)),
            .. (lugar.Ponteiro == AlteracoesDoDocumento.PonteiroDosFormularios ? ReordenacaoDasPartesMantidas(basePorIdentidade.Keys, enviadas, lugar) : []),
            .. PartesNaOrdem(daBase, itens.PropriedadeIdentificadora!).Where(parte => !identidadesEnviadas.Contains(parte.Identidade))
                .Select(parte => lugar.ParteAlterada(lugar.PonteiroDaParteAlterada(parte.Posicao, TipoDaAlteracao.ParteRetirada), parte.Identidade, TipoDaAlteracao.ParteRetirada)),
            .. (lugar.Ponteiro != AlteracoesDoDocumento.PonteiroDosFormularios ? ReordenacaoConferida(basePorIdentidade.Keys, enviadas, lugar, semPosicao) : []),
        ];
    }

    private IEnumerable<AlteracoesDoDocumento.Alteracao> DaParteEnviada(
        int posicao, string identidade, JsonNode? parte, Dictionary<string, JsonNode?> basePorIdentidade, FormaDoNo itens, LugarNoDocumento lugar, int ultimaMantida)
    {
        LugarNoDocumento naParte = lugar.NaParte(posicao, identidade);

        TipoDaAlteracao tipoInclusao = lugar.Ponteiro == AlteracoesDoDocumento.PonteiroDosFormularios && posicao < ultimaMantida
            ? TipoDaAlteracao.ParteIncluidaForaDoFim
            : TipoDaAlteracao.ParteIncluida;

        return basePorIdentidade.TryGetValue(identidade, out JsonNode? existente)
            ? Comparar(existente, parte, itens, naParte)
            : [lugar.ParteAlterada(naParte.Ponteiro, identidade, tipoInclusao),
                .. (publicadas.Obter(lugar.Ponteiro, identidade) is JsonNode anterior ? Comparar(anterior, parte, itens, naParte) : [])];
    }

    private static IEnumerable<AlteracoesDoDocumento.Alteracao> ReordenacaoConferida(
        IReadOnlyCollection<string> identidadesDaBase, List<(int Posicao, string Identidade, JsonNode? Parte)> enviadas, LugarNoDocumento lugar, ListaSemPosicao? semPosicao) =>
        semPosicao switch
        {
            null => ReordenacaoDasPartesMantidas(identidadesDaBase, enviadas, lugar),
            { OrdemConferidaPor: { } grupo } => enviadas.GroupBy(parte => IdentidadeDa(parte.Parte, grupo), StringComparer.Ordinal)
                .SelectMany(partes => ReordenacaoDasPartesMantidas(identidadesDaBase, [.. partes], lugar)),
            _ => [],
        };

    // A reordenação das partes que continuam muda a ordem do documento, e a posição é o que o documento escreve.
    private static IEnumerable<AlteracoesDoDocumento.Alteracao> ReordenacaoDasPartesMantidas(
        IEnumerable<string> identidadesDaBase, List<(int Posicao, string Identidade, JsonNode? Parte)> partesEnviadas, LugarNoDocumento lugar)
    {
        HashSet<string> daBase = [.. identidadesDaBase];
        HashSet<string> enviadas = [.. partesEnviadas.Select(static parte => parte.Identidade)];
        List<string> ordemDaBase = [.. identidadesDaBase.Where(enviadas.Contains)];
        List<(int Posicao, string Identidade, JsonNode? Parte)> mantidas = [.. partesEnviadas.Where(parte => daBase.Contains(parte.Identidade))];
        int primeiraMudanca = Enumerable.Range(0, Math.Min(ordemDaBase.Count, mantidas.Count))
            .Where(indice => !string.Equals(ordemDaBase[indice], mantidas[indice].Identidade, StringComparison.Ordinal))
            .DefaultIfEmpty(ordemDaBase.Count == mantidas.Count ? -1 : Math.Min(ordemDaBase.Count, mantidas.Count)).First();
        if (primeiraMudanca < 0) return [];
        string ponteiro = lugar.PonteiroDaParteAlterada(mantidas[primeiraMudanca].Posicao, TipoDaAlteracao.OrdemAlterada);
        return [lugar.ParteAlterada(ponteiro, null, TipoDaAlteracao.OrdemAlterada)];
    }

    private static Dictionary<string, JsonNode?> PartesPorIdentidade(JsonArray lista, string propriedadeIdentificadora) =>
        PartesNaOrdem(lista, propriedadeIdentificadora).GroupBy(static parte => parte.Identidade, StringComparer.Ordinal)
            .ToDictionary(static grupo => grupo.Key, static grupo => grupo.First().Parte, StringComparer.Ordinal);

    // A parte sem a propriedade identificadora é recusada pelo esquema antes da comparação.
    private static IEnumerable<(int Posicao, string Identidade, JsonNode? Parte)> PartesNaOrdem(JsonArray lista, string propriedadeIdentificadora) =>
        lista.Select((parte, posicao) => (Posicao: posicao, Identidade: IdentidadeDa(parte, propriedadeIdentificadora), Parte: parte))
            .Where(static parte => parte.Identidade is not null)
            .Select(static parte => (parte.Posicao, parte.Identidade!, parte.Parte));

    private static string? IdentidadeDa(JsonNode? parte, string propriedadeIdentificadora) =>
        parte is JsonObject objeto && objeto[propriedadeIdentificadora] is JsonValue valor && valor.TryGetValue(out string? identidade) ? identidade : null;
}
