namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using static ExigenciasDoDocumentoLidas;
using static LeituraDoJsonDoDocumento;

/// <summary>
/// Copia os formulários, os cálculos dos dados e a referência temporal dos dados do documento que passou pela forma. Cada parte de
/// lista leva a posição que tinha na lista enviada, e cada código como foi escrito; a data segue como texto. Os rótulos, o nome e o
/// código do modelo de origem são só de leitura e não são lidos. O bloco ausente fica vazio ou nulo, e quem confere o que falta é o
/// domínio.
/// </summary>
internal static class ColetaDoDocumentoLida
{
    internal static FormularioNoDocumento[] Formularios(JsonObject documento) =>
        [.. Itens(documento, "formularios").Select(static item => Formulario(item.Posicao, item.Item))];

    internal static CalculoNoDocumento[] CalculosDosDados(JsonObject documento) =>
        [.. Itens(Objeto(documento, "coleta"), "calculosDosDados").Select(static item => Calculo(item.Posicao, item.Item))];

    internal static OpcoesDoDadoNoDocumento[] OpcoesDosDados(JsonObject documento) =>
        [.. Itens(Objeto(documento, "coleta"), "opcoesDosDados").Select(static item => new OpcoesDoDadoNoDocumento(
            item.Posicao, Texto(item.Item, "dadoCodigo"),
            [.. Itens(item.Item, "opcoes").Select(static opcao => new OpcaoNoDocumento(opcao.Posicao, Texto(opcao.Item, "codigo"), Texto(opcao.Item, "rotulo")))],
            Valor<int>(item.Item, "quantidadeMinimaDeEscolhas"), Valor<int>(item.Item, "quantidadeMaximaDeEscolhas")))];

    internal static ReferenciaTemporalNoDocumento? ReferenciaTemporal(JsonObject documento) =>
        ReferenciaDaParte(Objeto(documento, "coleta"));

    internal static ReferenciaTemporalNoDocumento? ReferenciaDaParte(JsonObject? parte) =>
        Objeto(parte, "referenciaTemporalDosDados") is { } referencia
            ? new(Texto(referencia, "tipo"), Texto(referencia, "data"), Texto(referencia, "faseChave"))
            : null;

    private static FormularioNoDocumento Formulario(int posicao, JsonObject formulario) => new(
        posicao,
        Texto(formulario, "codigo"),
        Texto(formulario, "faseChave"))
    {
        Obrigatorio = Valor<bool>(formulario, "obrigatorio"),
        Titulo = Texto(formulario, "titulo"),
        PrazoDeEnvio = new(Valor<DateTimeOffset>(formulario, "inicioDoEnvio"), Valor<DateTimeOffset>(formulario, "fimDoEnvio")),
        ConsequenciaDaFaltaDeEnvio = CodigoDoCatalogo<ConsequenciaDoDescumprimento>(Texto(formulario, "consequenciaDaFaltaDeEnvio")),
        EtapaProdutoraChave = Texto(formulario, "etapaProdutoraChave"),
        PermiteEnviarComOCadastroEmAnalise = Valor<bool>(formulario, "permiteEnviarComOCadastroEmAnalise"),
        Paginas = [.. Itens(formulario, "paginas").Select(static item => Pagina(item.Posicao, item.Item))],
        Itens = ItensDoFormularioLidos.ItensDe(formulario, "itens"),
        Grupos = ItensDoFormularioLidos.Grupos(formulario),
        Termos = [.. Itens(formulario, "termos").Select(static item => Termo(item.Posicao, item.Item))],
    };

    private static PaginaNoDocumento Pagina(int posicao, JsonObject pagina) => new(posicao, Texto(pagina, "codigo"), Texto(pagina, "tipo"))
    {
        Bloco = Texto(pagina, "bloco"),
        Titulo = Texto(pagina, "titulo"),
        Descricao = Texto(pagina, "descricao"),
        Aviso = Texto(pagina, "aviso"),
        Exibicao = CondicoesOuNulas(pagina["exibicao"]),
    };

    private static TermoNoDocumento Termo(int posicao, JsonObject termo) => new(
        posicao,
        Texto(termo, "codigo"),
        Texto(termo, "termoCodigo"),
        NumeroComoTexto(termo, "versaoNumero"))
    {
        Exibicao = CondicoesOuNulas(termo["exibicao"]),
        Obrigatoriedade = ItensDoFormularioLidos.Obrigatoriedade(Objeto(termo, "obrigatoriedade")),
    };

    private static CalculoNoDocumento Calculo(int posicao, JsonObject calculo) => new(posicao, Texto(calculo, "codigoDoDado"))
    {
        Regras = [.. Itens(calculo, "regras").Select(static item => Regra(item.Posicao, item.Item))],
    };

    private static RegraDoCalculoNoDocumento Regra(int posicao, JsonObject regra) =>
        new(posicao, Texto(regra, "contribui"), CondicoesOuNulas(regra["quando"]));
}
