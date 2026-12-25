namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Pela rota no host real, as análises com bancas do processo inteiro, para quem cuida das bancas sem poder configurar o processo. A fase
/// é do CEPS; a versão seguinte do edital declara que a CGA cuida das bancas da etapa.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class AnalisesComBancasDoProcessoEndpointTests(CascadingFixture fixture)
{
    private const string MediaType = "application/vnd.uniplus.analises-com-bancas-do-processo.v1+json";
    private const string NaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";

    private static readonly string[] CamposDaAnalise =
        ["fase", "etapa", "unidade", "bancaDeclaradaId", "rotulo", "categorias", "modalidades", "bancas"];

    [Fact(DisplayName = "A lista traz as análises publicadas, inclusive a que não recebe convocados, e não deixa guardar a resposta")]
    public async Task Listar_QuemSoConsulta_TrazTudo()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CriarAsync(cliente);
        string conta = await ContaAsync(cenario, UnidadesDeTeste.Ceps);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.RotaDasAnalisesDoProcesso, conta);

        JsonElement[] analises = await AnalisesAsync(resposta);
        resposta.Headers.CacheControl!.ToString().Should().Be("no-store");
        resposta.Headers.ETag.Should().BeNull();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be(MediaType);
        Bancas(analises).Should().Contain([cenario.PrimeiraDocumental, cenario.BancaDeRecursos, cenario.PreAnalise, cenario.DaEtapa.BancaId]);
        ConferirADocumental(analises, cenario);
        ConferirADaEtapa(analises, cenario);
    }

    [Fact(DisplayName = "Cada unidade recebe as análises de que cuida na versão publicada, e não na configuração gravada no processo")]
    public async Task Listar_UnidadeDeclaradaNaEtapa_CadaUmaAsSuas()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CriarAsync(cliente);
        await DeclararCgaAsync(cenario);
        string daFase = await ContaAsync(cenario, UnidadesDeTeste.Ceps);
        string daEtapa = await ContaAsync(cenario, UnidadesDeTeste.Cga);

        using HttpResponseMessage respostaDaFase = await cenario.ConsultarAsync(cenario.RotaDasAnalisesDoProcesso, daFase);
        using HttpResponseMessage respostaDaEtapa = await cenario.ConsultarAsync(cenario.RotaDasAnalisesDoProcesso, daEtapa);

        Bancas(await AnalisesAsync(respostaDaFase)).Should().Contain(cenario.PrimeiraDocumental).And.NotContain(cenario.DaEtapa.BancaId);
        JsonElement unica = (await AnalisesAsync(respostaDaEtapa)).Should().ContainSingle().Which;
        unica.GetProperty("bancaDeclaradaId").GetGuid().Should().Be(cenario.DaEtapa.BancaId);
        unica.GetProperty("unidade").GetProperty("sigla").GetString().Should().Be("CGA");
    }

    [Fact(DisplayName = "Cada unidade que permite é registrada uma só vez, ainda que cuide de várias análises")]
    public async Task Listar_DuasUnidades_UmRegistroPorUnidade()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CriarAsync(cliente);
        await DeclararCgaAsync(cenario);
        string conta = await ContaAsync(cenario, UnidadesDeTeste.Ceps);
        await ConcederNaUnidadeAsync(conta, UnidadesDeTeste.Cga);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.RotaDasAnalisesDoProcesso, conta);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        RegistroDecisaoAcesso[] registros = [.. new DecisoesDeAcessoRegistradas(fixture).DoAtor(conta)];
        registros.Should().OnlyContain(static registro => registro.Permitido);
        registros.Select(static registro => registro.UnidadeProprietariaId)
            .Should().BeEquivalentTo(new Guid?[] { UnidadesDeTeste.Ceps.OrigemId, UnidadesDeTeste.Cga.OrigemId });
    }

    [Fact(DisplayName = "Sem poder consultar em unidade com banca, o processo responde como o que não existe")]
    public async Task Listar_SemPermissao_IgualAoInexistente()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CriarAsync(cliente);
        string soConfigura = await cenario.ContaComAsync(PermissaoSelecao.ProcessosConfigurar);
        string semBanca = await ContaAsync(cenario, UnidadesDeTeste.Cga);
        string comPermissao = await ContaAsync(cenario, UnidadesDeTeste.Ceps);
        string inexistente = $"/api/selecao/processos-seletivos/{Guid.CreateVersion7()}/analises-com-bancas";

        using HttpResponseMessage negada = await cenario.ConsultarAsync(cenario.RotaDasAnalisesDoProcesso, soConfigura);
        using HttpResponseMessage daOutra = await cenario.ConsultarAsync(cenario.RotaDasAnalisesDoProcesso, semBanca);
        using HttpResponseMessage ausente = await cenario.ConsultarAsync(inexistente, comPermissao);

        await ConferirRecusaAsync(negada, HttpStatusCode.NotFound, NaoEncontrado);
        await ConferirRecusaAsync(daOutra, HttpStatusCode.NotFound, NaoEncontrado);
        await ConferirRecusaAsync(ausente, HttpStatusCode.NotFound, NaoEncontrado);
    }

    [Fact(DisplayName = "Quem está inscrito no processo recebe 403, mesmo com a permissão")]
    public async Task Listar_Inscrito_Responde403()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CriarAsync(cliente);
        string conta = await ContaAsync(cenario, UnidadesDeTeste.Ceps);
        await InscreverAsync(cenario, conta);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.RotaDasAnalisesDoProcesso, conta);

        await ConferirRecusaAsync(resposta, HttpStatusCode.Forbidden, "uniplus.auth.impedido_por_inscricao_no_processo");
    }

    [Fact(DisplayName = "Sem sessão a rota responde 401, e o formato que ela não oferece responde 406")]
    public async Task Listar_SemSessaoOuFormatoDesconhecido_Recusa()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CriarAsync(cliente);
        string conta = await ContaAsync(cenario, UnidadesDeTeste.Ceps);

        using HttpResponseMessage semSessao = await cliente.GetAsync(new Uri(cenario.RotaDasAnalisesDoProcesso, UriKind.Relative));
        using HttpResponseMessage semFormato = await cenario.EnviarAsync(HttpMethod.Get, cenario.RotaDasAnalisesDoProcesso, conta,
            static pedido => pedido.Headers.Accept.ParseAdd("application/vnd.uniplus.analises-com-bancas-do-processo.v2+json"));

        semSessao.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        semFormato.StatusCode.Should().Be(HttpStatusCode.NotAcceptable);
    }

    private Task<CenarioDasFormasDeEncaminhamento> CriarAsync(HttpClient cliente) =>
        CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente, comBancaNaEtapa: true);

    private static Task<string> ContaAsync(CenarioDasFormasDeEncaminhamento cenario, UnidadeResponsavelSnapshot unidade) =>
        cenario.ContaNaUnidadeAsync(unidade, PermissaoSelecao.BancasConsultar);

    private async Task ConcederNaUnidadeAsync(string conta, UnidadeResponsavelSnapshot unidade)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [PermissaoSelecao.BancasConsultar.Codigo]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(unidade.OrigemId));
    }

    private static async Task DeclararCgaAsync(CenarioDasFormasDeEncaminhamento cenario)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        await ProcessoComUnidadeDasBancas.DeclararUnidadeDasBancasAsync(contexto, cenario.ProcessoId, UnidadesDeTeste.Cga);
    }

    private static async Task InscreverAsync(CenarioDasFormasDeEncaminhamento cenario, string conta)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, DateTimeOffset.UtcNow);
        inscricao.EmissorToken = TestAuthHandler.DefaultIssuer;
        inscricao.ContaId = conta;
        contexto.Add(inscricao);
        await contexto.SaveChangesAsync();
    }

    private static void ConferirADocumental(JsonElement[] analises, CenarioDasFormasDeEncaminhamento cenario)
    {
        JsonElement documental = Analise(analises, cenario.PrimeiraDocumental);
        documental.EnumerateObject().Select(static campo => campo.Name).Should().Equal(CamposDaAnalise);
        documental.GetProperty("fase").GetProperty("id").GetGuid().Should().Be(cenario.FaseId);
        documental.GetProperty("fase").GetProperty("organizadaEmChamadas").GetBoolean().Should().BeTrue();
        documental.GetProperty("etapa").ValueKind.Should().Be(JsonValueKind.Null);
        documental.GetProperty("unidade").GetProperty("sigla").GetString().Should().Be("CEPS");
        documental.GetProperty("bancas").EnumerateArray().Select(static banca =>
                (banca.GetProperty("bancaId").GetGuid(), banca.GetProperty("numero").GetInt32()))
            .Should().Equal((cenario.PrimeiraDocumental, 1), (cenario.SegundaDocumental, 2));
    }

    private static void ConferirADaEtapa(JsonElement[] analises, CenarioDasFormasDeEncaminhamento cenario)
    {
        JsonElement daEtapa = Analise(analises, cenario.DaEtapa.BancaId);
        daEtapa.GetProperty("etapa").GetProperty("id").GetGuid().Should().Be(cenario.DaEtapa.EtapaId);
        daEtapa.GetProperty("etapa").GetProperty("nome").GetString().Should().NotBeNullOrWhiteSpace();
        Bancas(analises)[^1].Should().Be(cenario.DaEtapa.BancaId, "as análises da fase vêm antes das análises das etapas");
    }

    private static JsonElement Analise(JsonElement[] analises, Guid banca) =>
        analises.Single(analise => analise.GetProperty("bancaDeclaradaId").GetGuid() == banca);

    private static Guid[] Bancas(JsonElement[] analises) =>
        [.. analises.Select(static analise => analise.GetProperty("bancaDeclaradaId").GetGuid())];

    private static async Task<JsonElement[]> AnalisesAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        return [.. documento.RootElement.Clone().GetProperty("analises").EnumerateArray()];
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        corpo.Should().NotContain("analises\":").And.NotContain("bancaDeclaradaId");
        using JsonDocument documento = JsonDocument.Parse(corpo);
        documento.RootElement.GetProperty("code").GetString().Should().Be(codigo);
    }
}
