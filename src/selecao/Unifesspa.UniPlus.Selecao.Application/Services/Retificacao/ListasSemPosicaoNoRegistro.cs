namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using System.Collections.Frozen;
using System.Globalization;

/// <summary>
/// Uma lista que o registro da configuração publicada não guarda na ordem do arquivo.
/// </summary>
/// <param name="Caminho">O caminho da lista no documento, com <c>*</c> no lugar de cada posição.</param>
/// <param name="Identidade">As propriedades que, juntas, dizem qual é o item; vazio quando só o conteúdo inteiro o diz.</param>
/// <param name="OrdemConferidaPor">A propriedade que separa os itens em grupos dentro dos quais a ordem é gravada e continua conferida.</param>
/// <param name="CampoDaOrdem">O campo do item que declara a posição dele; nulo quando nada no item a declara.</param>
internal sealed record ListaSemPosicao(string Caminho, IReadOnlyList<string> Identidade, string? OrdemConferidaPor = null, string? CampoDaOrdem = null);

/// <summary>
/// As listas do documento cuja ordem o arquivo enviado pode mudar sem mudar a configuração, por uma de duas razões. Na lista com
/// <see cref="ListaSemPosicao.CampoDaOrdem"/>, a razão é permanente: a posição é a que o campo do item declara, e o lugar no arquivo
/// nunca conta. Nas demais, é temporária: o registro publicado ainda não guarda a posição que o arquivo escreveu, e a lista sai
/// daqui quando passar a guardá-la.
/// </summary>
internal static class ListasSemPosicaoNoRegistro
{
    private const string Fase = "/cronograma/fases/*";
    private const string Etapa = "/etapas/*";
    private const string Formulario = "/formularios/*";
    private const string Item = Formulario + "/itens/*";
    private const string Grupo = Formulario + "/grupos/*";
    private const string Subitem = Grupo + "/subitens/*";
    private const string Exigencia = "/documentosExigidos/exigencias/*";
    private const string RegraDeComprovacao = "/documentosExigidos/regrasDeComprovacao/*";
    private const string ItensDaRegra = "/itens/*";

    private static readonly FrozenDictionary<string, ListaSemPosicao> PorCaminho =
        Listas().ToFrozenDictionary(static lista => lista.Caminho, StringComparer.Ordinal);

    public static IReadOnlyCollection<ListaSemPosicao> Todas => PorCaminho.Values;

    /// <summary>A lista que está no ponteiro dado, ou <see langword="null"/> quando a ordem dela é conferida.</summary>
    public static ListaSemPosicao? Em(string ponteiro) => PorCaminho.GetValueOrDefault(CaminhoDe(ponteiro));

    // A regra de comprovação contém regras da mesma forma, em qualquer profundidade: o caminho da interna é o da regra.
    internal static string CaminhoDe(string ponteiro)
    {
        string caminho = string.Join('/', ponteiro.Split('/').Select(static segmento =>
            int.TryParse(segmento, NumberStyles.None, CultureInfo.InvariantCulture, out _) ? "*" : segmento));
        if (!caminho.StartsWith(RegraDeComprovacao, StringComparison.Ordinal))
        {
            return caminho;
        }

        int fim = RegraDeComprovacao.Length;
        while (caminho.AsSpan(fim).StartsWith(ItensDaRegra, StringComparison.Ordinal))
        {
            fim += ItensDaRegra.Length;
        }

        return string.Concat(RegraDeComprovacao, caminho.AsSpan(fim));
    }

    private static IEnumerable<ListaSemPosicao> Listas() =>
    [
        .. DasFasesEEtapas(),
        .. DosFormularios(),
        .. DasVagasEDaClassificacao(),
        .. DosDocumentosExigidos(),
        new("/atendimento/condicoes", ["condicaoCodigo"]),
        new("/atendimento/recursos", ["recursoCodigo"]),
        new("/atendimento/tiposDeficiencia", ["tipoDeficienciaCodigo"]),
        new("/coleta/opcoesDosDados", ["dadoCodigo"]),
        new("/coleta/calculosDosDados", ["codigoDoDado"]),
        .. Condicoes("/coleta/calculosDosDados/*/regras/*/quando"),
        new("/divulgacao/camposPublicos", []),
        new("/taxaDeInscricao/fundamentos", []),
        new("/motivosDeDecisao", ["faseChave", "etapaChave", "tipoDeDecisaoCodigo", "codigo"]),
    ];

    private static IEnumerable<ListaSemPosicao> DasFasesEEtapas() =>
    [
        .. DoLugar(Fase, Fase + "/bancasRequeridas"),
        .. DoLugar(Etapa, Etapa + "/bancas"),
        new(Fase + "/bancasRequeridas/*/categoriasDocumentoCodigos", []),
        new(Fase + "/regraRecurso/procedimentosDeRecurso", []),
        .. Condicoes(Fase + "/regraDeHomologacao/alternativas/*/condicoes/*/enquadramento"),
        new(Etapa + "/recursos", []),
        new(Etapa + "/recursos/*/procedimentosDeRecurso", []),
    ];

    private static IEnumerable<ListaSemPosicao> DoLugar(string lugar, string bancas) =>
    [
        new(lugar + "/publicacoesPrevistas", ["atoCodigo", "papel"]),
        new(lugar + "/tiposDeDecisao", []),
        new(bancas, ["chave"], OrdemConferidaPor: "tipoBancaCodigo"),
        new(bancas + "/*/modalidadesDaConvocacao", []),
    ];

    private static IEnumerable<ListaSemPosicao> DosFormularios() =>
    [
        new(Formulario + "/itens", ["codigoDoDado"], CampoDaOrdem: "ordem"),
        new(Formulario + "/grupos", ["codigo"], CampoDaOrdem: "ordem"),
        new(Grupo + "/subitens", ["codigoDoDado"], CampoDaOrdem: "ordem"),
        .. Condicoes(Formulario + "/paginas/*/exibicao"),
        .. Condicoes(Formulario + "/termos/*/exibicao"),
        .. Condicoes(Formulario + "/termos/*/obrigatoriedade/quando"),
        .. Condicoes(Grupo + "/exibicao"),
        .. Condicoes(Grupo + "/obrigatoriedade/quando"),
        .. DaPergunta(Item),
        .. Condicoes(Item + "/impedimento/quando"),
        .. DaPergunta(Subitem),
    ];

    private static IEnumerable<ListaSemPosicao> DaPergunta(string pergunta) =>
    [
        .. Condicoes(pergunta + "/exibicao"),
        .. Condicoes(pergunta + "/obrigatoriedade/quando"),
        new(pergunta + "/restricoes", ["tipo"]),
        new(pergunta + "/restricoes/*/codigosDosDados", []),
        new(pergunta + "/restricoes/*/entradas", []),
        new(pergunta + "/restricoes/*/entradas/*/valores", []),
        .. Condicoes(pergunta + "/restricoes/*/entradas/*/quando"),
    ];

    private static IEnumerable<ListaSemPosicao> DasVagasEDaClassificacao() =>
    [
        new("/distribuicaoVagas", ["ofertaCursoCodigo"]),
        new("/cadastroDeReserva", ["numeroDaChamada"], CampoDaOrdem: "numeroDaChamada"),
        new("/distribuicaoVagas/*/modalidades", ["codigo"]),
        new("/distribuicaoVagas/*/ajusteDoQuadro/modalidadeCodigos", []),
        new("/ordemDeRemanejamento/destinos", [], OrdemConferidaPor: "modalidadeOrigemCodigo"),
        new("/classificacao/regrasEliminacao", []),
        new("/classificacao/criteriosDeDesempate/*/parametros/valor", []),
    ];

    private static IEnumerable<ListaSemPosicao> DosDocumentosExigidos() =>
    [
        new("/documentosExigidos/exigencias", ["chave"]),
        .. Condicoes(Exigencia + "/condicoes"),
        new(Exigencia + "/basesLegais", ["referencia"]),
        new(Exigencia + "/dadosComprovados", []),
        new(Exigencia + "/formatosPermitidos/lista", ["formato"]),
        new(RegraDeComprovacao + "/basesLegais", ["referencia"]),
        new(RegraDeComprovacao + "/ocorrenciasEsperadas", []),
    ];

    // As alternativas, as comparações de cada uma e os valores de cada comparação: a condição se avalia por conjunto.
    private static IEnumerable<ListaSemPosicao> Condicoes(string alternativas) =>
        [new(alternativas, []), new(alternativas + "/*", []), new(alternativas + "/*/*/valor", [])];
}
