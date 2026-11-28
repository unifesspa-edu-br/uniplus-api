namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using static ExigenciasDoDocumentoLidas;
using static LeituraDoJsonDoDocumento;

/// <summary>
/// Copia os itens, os grupos, as opções e as restrições de valor de um formulário, cada um com a posição que tinha na lista enviada
/// (os subitens, a posição dentro do grupo) e a <c>ordem</c> escrita no item e no grupo. O tipo de campo, a classificação e os
/// rótulos de leitura não são lidos.
/// </summary>
internal static class ItensDoFormularioLidos
{
    internal static ItemNoDocumento[] ItensDe(JsonObject pai, string propriedade) =>
        [.. Itens(pai, propriedade).Select(static item => Item(item.Posicao, item.Item))];

    internal static GrupoNoDocumento[] Grupos(JsonObject formulario) =>
        [.. Itens(formulario, "grupos").Select(static item => Grupo(item.Posicao, item.Item))];

    // Sem o tipo escrito, o domínio é que recusa a obrigatoriedade; o bloco ausente é nulo.
    internal static ObrigatoriedadeNoDocumento? Obrigatoriedade(JsonObject? bloco) =>
        bloco is null ? null : new(Texto(bloco, "tipo"), CondicoesOuNulas(bloco["quando"]));

    private static ItemNoDocumento Item(int posicao, JsonObject item) => new(
        posicao,
        Texto(item, "codigoDoDado"),
        Texto(item, "paginaCodigo"),
        NumeroComoTexto(item, "ordem"))
    {
        Rotulo = Texto(item, "rotulo"),
        Ajuda = Texto(item, "ajuda"),
        PedirConfirmacao = Valor<bool>(item, "pedirConfirmacao"),
        Obrigatoriedade = Obrigatoriedade(Objeto(item, "obrigatoriedade")),
        Exibicao = CondicoesOuNulas(item["exibicao"]),
        Restricoes = [.. Itens(item, "restricoes").Select(static restricao => Restricao(restricao.Posicao, restricao.Item))],
        Impedimento = Impedimento(Objeto(item, "impedimento")),
        Opcoes = [.. Itens(item, "opcoes").Select(static opcao => Opcao(opcao.Posicao, opcao.Item))],
    };

    private static GrupoNoDocumento Grupo(int posicao, JsonObject grupo) => new(
        posicao,
        Texto(grupo, "codigo"),
        Texto(grupo, "paginaCodigo"),
        NumeroComoTexto(grupo, "ordem"))
    {
        Rotulo = Texto(grupo, "rotulo"),
        Minimo = NumeroComoTexto(grupo, "minimo"),
        Maximo = NumeroComoTexto(grupo, "maximo"),
        IncluiCandidato = Valor<bool>(grupo, "incluiCandidato"),
        Exibicao = CondicoesOuNulas(grupo["exibicao"]),
        Obrigatoriedade = Obrigatoriedade(Objeto(grupo, "obrigatoriedade")),
        Subitens = ItensDe(grupo, "subitens"),
    };

    private static ImpedimentoNoDocumento? Impedimento(JsonObject? bloco) =>
        bloco is null ? null : new(CondicoesOuNulas(bloco["quando"]), Texto(bloco, "mensagem"));

    private static OpcaoNoDocumento Opcao(int posicao, JsonObject opcao) => new(posicao, Texto(opcao, "codigo"), Texto(opcao, "rotulo"));

    private static RestricaoDeValorNoDocumento Restricao(int posicao, JsonObject restricao) => new(posicao, Texto(restricao, "tipo"))
    {
        Minimo = NumeroComoTexto(restricao, "minimo"),
        Maximo = NumeroComoTexto(restricao, "maximo"),
        Entradas = [.. Itens(restricao, "entradas").Select(static entrada => Entrada(entrada.Item))],
        CodigosDosDados = [.. Textos(restricao, "codigosDosDados")],
        DataMinima = LimiteDeData(Objeto(restricao, "dataMinima")),
        DataMaxima = LimiteDeData(Objeto(restricao, "dataMaxima")),
    };

    private static EntradaDeOpcoesNoDocumento Entrada(JsonObject entrada) => new(CondicoesOuNulas(entrada["quando"]), [.. Textos(entrada, "valores")]);

    // A data segue como texto, como foi escrita; o domínio confere o formato.
    private static LimiteDeDataNoDocumento? LimiteDeData(JsonObject? limite) => limite is null
        ? null
        : new(Texto(limite, "referenciaDaData"), Texto(limite, "data"), Valor<int>(limite, "anos"), Valor<int>(limite, "dias"));
}
