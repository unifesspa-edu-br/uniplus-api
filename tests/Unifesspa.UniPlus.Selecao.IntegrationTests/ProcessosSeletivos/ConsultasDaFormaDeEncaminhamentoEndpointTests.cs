namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As análises da fase e o modo de distribuição das pessoas de cada uma, lidos pelas rotas no host real.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ConsultasDaFormaDeEncaminhamentoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A lista traz as análises com bancas, com todos os campos, inclusive os nulos, e não deixa guardar a resposta")]
    public async Task Listar_SemDefinicao_TrazTodosOsCampos()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);

        JsonElement lista = await CorpoAsync(resposta);
        resposta.Headers.CacheControl!.ToString().Should().Be("no-store");
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.analises-com-bancas.v1+json");
        Documental(lista, cenario).GetProperty("podeAlterar").GetBoolean().Should().BeFalse();
        lista.GetProperty("analises").EnumerateArray().Select(static item => item.GetProperty("bancaDeclaradaId").GetGuid())
            .Should().NotContain(cenario.SegundaDocumental);
        ConferirAnaliseSemDefinicao(Documental(lista, cenario), cenario);
    }

    [Fact(DisplayName = "Quem só consulta as bancas na unidade recebe as regras do edital, com os campos nulos presentes")]
    public async Task Listar_SoComConsultaDasBancas_TrazAsRegrasDoEdital()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);

        JsonElement analise = Documental(await CorpoAsync(resposta), cenario);
        ConferirRegrasDaAnalise(analise);
        analise.GetProperty("bancas").EnumerateArray().ToList().ForEach(ConferirRegrasDaBanca);
    }

    private static void ConferirRegrasDaAnalise(JsonElement analise)
    {
        analise.GetProperty("modalidadesAtendidas").EnumerateArray()
            .Select(static item => (item.GetProperty("codigo").GetString(), item.GetProperty("nome").GetString()))
            .Should().Equal(("AC", ModalidadesNoCadastroDeTeste.NomeDe("AC")));
        analise.GetProperty("atendeTodasAsModalidades").GetBoolean().Should().BeTrue();
        analise.GetProperty("faseOrganizadaEmChamadas").GetBoolean().Should().BeTrue();
        analise.GetProperty("categorias").GetArrayLength().Should().Be(0);
        analise.GetProperty("regraDeRecursoDaFase").GetProperty("prazoValor").GetDecimal().Should().Be(2m);
        analise.GetProperty("regrasDeRecursoDaEtapa").GetArrayLength().Should().Be(0);
    }

    private static void ConferirRegrasDaBanca(JsonElement banca)
    {
        banca.GetProperty("regraDeDeliberacao").GetProperty("integrantes").GetInt32().Should().Be(3);
        banca.GetProperty("consequenciaDaAusencia").ValueKind.Should().Be(JsonValueKind.Null);
        banca.GetProperty("impedeQuemAvaliouDeJulgarORecurso").ValueKind.Should().Be(JsonValueKind.Null);
        banca.GetProperty("encerraRecursoNaPrimeiraInstancia").GetBoolean().Should().BeFalse();
    }

    private static void ConferirBancasSemIntegrantes(JsonElement analise, CenarioDasFormasDeEncaminhamento cenario)
    {
        analise.GetProperty("bancas").EnumerateArray().Select(static banca =>
                (banca.GetProperty("bancaId").GetGuid(), banca.GetProperty("numero").GetInt32(), banca.GetProperty("prontaParaReceber").GetBoolean()))
            .Should().Equal((cenario.PrimeiraDocumental, 1, false), (cenario.SegundaDocumental, 2, false));
        analise.GetProperty("bancas").EnumerateArray().Should().OnlyContain(static banca => banca.GetProperty("integrantes").GetArrayLength() == 0);
    }

    private static void ConferirAnaliseSemDefinicao(JsonElement analise, CenarioDasFormasDeEncaminhamento cenario)
    {
        analise.GetProperty("etapaId").ValueKind.Should().Be(JsonValueKind.Null);
        analise.GetProperty("nomeDaEtapa").ValueKind.Should().Be(JsonValueKind.Null);
        analise.GetProperty("nomeDaFase").GetString().Should().NotBeNullOrWhiteSpace();
        analise.GetProperty("modalidades").EnumerateArray().Select(static item => item.GetString()).Should().Equal("AC");
        ConferirBancasSemIntegrantes(analise, cenario);
        analise.GetProperty("aceitaOutraBanca").GetBoolean().Should().BeTrue();
        analise.GetProperty("temEntrevista").GetBoolean().Should().BeFalse();
        analise.GetProperty("faltaSegundaBanca").GetBoolean().Should().BeFalse();
        analise.GetProperty("bancas").EnumerateArray().Select(static banca => banca.GetProperty("localDoEdital").ValueKind)
            .Should().OnlyContain(static tipo => tipo == JsonValueKind.Null);
        analise.GetProperty("formaDeEncaminhamento").GetProperty("etag").GetString().Should().Be("\"0\"");
        analise.GetProperty("formaDeEncaminhamento").GetProperty("aviso").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Fact(DisplayName = "A análise de recursos vem na lista marcada como tal, sem modo de distribuição e com a banca dela")]
    public async Task Listar_AnaliseDeRecursos_SemModo()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);

        JsonElement lista = await CorpoAsync(resposta);
        JsonElement recursos = lista.GetProperty("analises").EnumerateArray().Single(static item => item.GetProperty("julgaRecurso").GetBoolean());
        recursos.GetProperty("bancaDeclaradaId").GetGuid().Should().Be(cenario.BancaDeRecursos);
        recursos.GetProperty("formaDeEncaminhamento").ValueKind.Should().Be(JsonValueKind.Null);
        recursos.GetProperty("bancas").EnumerateArray().Should().ContainSingle();
    }

    [Fact(DisplayName = "A análise definida vem sem aviso, com o histórico e a revisão no cabeçalho")]
    public async Task Obter_ComDefinicao_TrazHistoricoERevisao()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        await cenario.DefinirNoBancoAsync(FormaDeEncaminhamento.Automatica);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);

        using HttpResponseMessage obtida = await cenario.ConsultarAsync(cenario.RotaDaForma(cenario.PrimeiraDocumental), conta);
        using HttpResponseMessage listada = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);

        obtida.Headers.ETag!.ToString().Should().Be("\"1\"");
        obtida.Headers.CacheControl!.ToString().Should().Be("no-store");
        ConferirDefinicaoComHistorico(await CorpoAsync(obtida));
        JsonElement lista = await CorpoAsync(listada);
        Documental(lista, cenario).GetProperty("podeAlterar").GetBoolean().Should().BeTrue();
        Documental(lista, cenario).GetProperty("formaDeEncaminhamento").GetProperty("etag").GetString().Should().Be("\"1\"");
    }

    private static void ConferirDefinicaoComHistorico(JsonElement forma)
    {
        forma.GetProperty("forma").GetProperty("codigo").GetString().Should().Be("AUTOMATICA");
        forma.GetProperty("aviso").ValueKind.Should().Be(JsonValueKind.Null);
        JsonElement mudanca = forma.GetProperty("mudancas").EnumerateArray().Should().ContainSingle().Which;
        mudanca.GetProperty("formaAnterior").ValueKind.Should().Be(JsonValueKind.Null);
        mudanca.GetProperty("definidaPorNome").GetString().Should().Be(ApoioDasFormasDeEncaminhamento.Autora.Nome);
    }

    [Fact(DisplayName = "Sem a permissão, o que existe responde como o que não existe, sem mostrar modo nem banca")]
    public async Task SemPermissao_IgualAoInexistente()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        await cenario.DefinirNoBancoAsync(FormaDeEncaminhamento.Automatica);
        string semPermissao = Guid.NewGuid().ToString();
        string comPermissao = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar);
        string bancaInexistente = cenario.RotaDaForma(Guid.NewGuid());

        using HttpResponseMessage negada = await cenario.ConsultarAsync(cenario.RotaDaForma(cenario.PrimeiraDocumental), semPermissao);
        using HttpResponseMessage inexistente = await cenario.ConsultarAsync(bancaInexistente, comPermissao);
        using HttpResponseMessage lista = await cenario.ConsultarAsync(cenario.RotaDaLista, semPermissao);

        await ConferirRecusaAsync(negada, "uniplus.selecao.banca.nao_encontrada");
        await ConferirRecusaAsync(inexistente, "uniplus.selecao.banca.nao_encontrada");
        await ConferirRecusaAsync(lista, "uniplus.selecao.processo_seletivo.nao_encontrado");
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, string codigo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        resposta.Headers.CacheControl!.ToString().Should().Be("no-store");
        resposta.Headers.ETag.Should().BeNull();
        corpo.Should().NotContain("AUTOMATICA").And.NotContain("mudancas").And.NotContain("analises");
        using JsonDocument documento = JsonDocument.Parse(corpo);
        documento.RootElement.GetProperty("code").GetString().Should().Be(codigo);
    }

    [Fact(DisplayName = "Sem modo definido, a pré-análise, que tem uma só banca, aparece no modo manual e com o aviso")]
    public async Task Listar_PreAnaliseSemDefinicao_ApareceNoModoManual()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);

        JsonElement analise = (await CorpoAsync(resposta)).GetProperty("analises").EnumerateArray()
            .Single(item => item.GetProperty("bancaDeclaradaId").GetGuid() == cenario.PreAnalise);
        analise.GetProperty("bancas").EnumerateArray().Select(static banca => banca.GetProperty("bancaId").GetGuid())
            .Should().Equal(cenario.PreAnalise);
        JsonElement forma = analise.GetProperty("formaDeEncaminhamento");
        forma.GetProperty("forma").GetProperty("codigo").GetString().Should().Be("MANUAL");
        forma.GetProperty("definida").GetBoolean().Should().BeFalse();
        forma.GetProperty("aviso").GetString().Should().NotBeNullOrWhiteSpace();
    }

    private static JsonElement Documental(JsonElement lista, CenarioDasFormasDeEncaminhamento cenario) =>
        lista.GetProperty("analises").EnumerateArray().Single(analise => analise.GetProperty("bancaDeclaradaId").GetGuid() == cenario.PrimeiraDocumental);

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        return documento.RootElement.Clone();
    }
}
