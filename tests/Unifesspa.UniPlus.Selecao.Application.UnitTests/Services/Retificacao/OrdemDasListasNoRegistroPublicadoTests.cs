namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao.PublicacaoDoDocumentoDeTeste;

/// <summary>
/// Cada lista que o esquema aceita é publicada em duas ordens. A que volta na ordem do arquivo tem a posição guardada no registro e
/// continua conferida; a que volta igual nas duas não a guarda, e tem de estar entre as listas em que a ordem não conta.
/// </summary>
public sealed class OrdemDasListasNoRegistroPublicadoTests
{
    // Listas que a forma geral do esquema prevê, mas nenhum arquivo aceito pode trazer neste lugar.
    private static readonly string[] NuncaEscritas =
    [
        "/etapas/*/bancas/*/categoriasDocumentoCodigos",
        "/formularios/*/grupos/*/subitens/*/impedimento/quando",
        "/formularios/*/grupos/*/subitens/*/impedimento/quando/*",
        "/formularios/*/grupos/*/subitens/*/impedimento/quando/*/*/valor",
    ];

    // Só as versões antigas a trazem: a publicação nova declara o preenchimento das vagas no lugar dela.
    private const string DestinosDaOrdemAntiga = "/ordemDeRemanejamento/destinos";

    // A regra escolhida fixa a ordem: a leitura recusa a lista em outra ordem.
    private static readonly string[] OrdemFixadaPelaRegra =
        ["/preenchimentoDasVagas/ordemDeOcupacao", "/preenchimentoDasVagas/quadroDeRemanejamento/*/destinos"];

    public static TheoryData<string> ListasPublicaveis =>
        [.. PontosDoDocumento.Listas(Forma).Except(NuncaEscritas).Except(OrdemFixadaPelaRegra).Where(static lista => lista != DestinosDaOrdemAntiga)];

    [Fact]
    public void Recusas_DocumentosDeTeste_NaoTemNenhuma() =>
        Recusas(Completo()).Concat(Recusas(ComImportacao())).Should().BeEmpty();

    [Fact]
    public void Comparar_MesmoArquivoQueCriouAVersao_NaoApontaDiferenca() =>
        DiferencasContraAPropriaVersao(Completo()).Concat(DiferencasContraAPropriaVersao(ComImportacao())).Should().BeEmpty();

    [Theory]
    [MemberData(nameof(ListasPublicaveis))]
    public void Publicar_ListaEmOutraOrdem_SoVoltaNaOrdemDoArquivoAListaConferida(string lista)
    {
        (JsonObject original, JsonObject trocado) = EmDuasOrdens(lista);

        bool voltaNaOrdemDoArquivo = !JsonNode.DeepEquals(ProjecaoCom(lista, original), ProjecaoCom(lista, trocado));

        bool ordemConferida = ListasSemPosicaoNoRegistro.Em(lista) is null or { OrdemConferidaPor: not null };
        voltaNaOrdemDoArquivo.Should().Be(ordemConferida);
    }

    [Theory]
    [MemberData(nameof(ListasPublicaveis))]
    public void Comparar_ArquivoComAListaEmOutraOrdemContraAPropriaVersao_NaoApontaDiferenca(string lista) =>
        DiferencasContraAPropriaVersao(EmDuasOrdens(lista).Trocado).Should().BeEmpty();

    [Theory]
    [InlineData("/cronograma/fases/3/bancasRequeridas")]
    [InlineData("/etapas/0/bancas")]
    public void Publicar_BancasDeTiposDiferentesEmOutraOrdem_VoltamNaMesmaOrdem(string bancas)
    {
        JsonObject trocado = ComItensTrocados(Completo(), bancas, posicao: 1);

        string lista = ListasSemPosicaoNoRegistro.CaminhoDe(bancas);
        JsonNode.DeepEquals(ProjecaoCom(lista, Completo()), ProjecaoCom(lista, trocado)).Should().BeTrue();
        Comparar(Publicar(Completo()), trocado).Itens.Should().BeEmpty();
    }

    [Fact]
    public void Recusas_OrdemFixadaPelaRegraEmOutraOrdem_ApontamALista() =>
        OrdemFixadaPelaRegra.Should().OnlyContain(lista =>
            ListasSemPosicaoNoRegistro.Em(lista) == null && Recusas(EmDuasOrdens(lista).Trocado).Count > 0);

    [Fact]
    public void Todas_CadaLista_ExisteNoEsquemaEPodeSerEscrita() =>
        ListasSemPosicaoNoRegistro.Todas.Select(static lista => lista.Caminho)
            .Should().BeSubsetOf(PontosDoDocumento.Listas(Forma).Except(NuncaEscritas));

    [Fact]
    public void Todas_ListaComCampoDaOrdem_OCampoExisteNoItem()
    {
        string[] campos = [.. ListasSemPosicaoNoRegistro.Todas.Where(static lista => lista.CampoDaOrdem is not null)
            .Select(static lista => $"{lista.Caminho}/*/{lista.CampoDaOrdem}")];

        campos.Should().BeEquivalentTo("/cadastroDeReserva/*/numeroDaChamada", "/formularios/*/itens/*/ordem",
            "/formularios/*/grupos/*/ordem", "/formularios/*/grupos/*/subitens/*/ordem");
        campos.Should().BeSubsetOf(PontosDoDocumento.Propriedades(Forma));
    }

    private static (JsonObject Original, JsonObject Trocado) EmDuasOrdens(string lista)
    {
        (JsonObject Documento, string Ponteiro)[] casos =
            [.. new[] { Completo(), ComImportacao() }.SelectMany(documento => PontosDoDocumento.Em(documento, lista).Select(ponteiro => (documento, ponteiro)))
                .Where(static caso => PonteiroJson.Resolver(caso.documento, caso.ponteiro) is JsonArray { Count: > 1 })];
        casos.Should().NotBeEmpty($"o documento de teste precisa de dois itens em {lista}");
        return (casos[0].Documento, ComItensTrocados(casos[0].Documento, casos[0].Ponteiro, posicao: 0));
    }

    private static JsonObject ComItensTrocados(JsonObject documento, string ponteiro, int posicao)
    {
        JsonObject trocado = documento.DeepClone().AsObject();
        JsonArray lista = PonteiroJson.Resolver(trocado, ponteiro)!.AsArray();
        JsonNode? item = lista[posicao];
        lista.RemoveAt(posicao);
        lista.Insert(posicao + 1, item);
        return trocado;
    }

    // As outras listas ficam em ordem de conteúdo, para que só a ordem da lista observada distinga as duas publicações.
    private static JsonNode? ProjecaoCom(string lista, JsonObject documento)
    {
        JsonObject projecao = Projetar(Publicar(documento));
        new NormalizacaoDoDocumento(Forma).ParaComparar(projecao);
        return ComOutrasListasOrdenadas(projecao, string.Empty, lista);
    }

    private static JsonNode? ComOutrasListasOrdenadas(JsonNode? no, string ponteiro, string lista) => no switch
    {
        JsonObject objeto => new JsonObject(objeto.OrderBy(static propriedade => propriedade.Key, StringComparer.Ordinal).Select(propriedade =>
            KeyValuePair.Create(propriedade.Key, ComOutrasListasOrdenadas(propriedade.Value, $"{ponteiro}/{propriedade.Key}", lista)))),
        JsonArray itens => Ordenados(itens.Select((item, posicao) => ComOutrasListasOrdenadas(item, $"{ponteiro}/{posicao}", lista)),
            ListasSemPosicaoNoRegistro.CaminhoDe(ponteiro) == lista),
        _ => no?.DeepClone(),
    };

    private static JsonArray Ordenados(IEnumerable<JsonNode?> itens, bool naOrdemDaProjecao) =>
        new([.. naOrdemDaProjecao ? itens : itens.OrderBy(static item => item?.ToJsonString(), StringComparer.Ordinal)]);
}
