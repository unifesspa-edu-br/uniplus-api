namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Pela rota no host real, quem vê e define o modo de distribuição antes e depois de a versão do edital declarar que a CGA cuida das
/// bancas da etapa; a fase é do CEPS.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class FormaDeEncaminhamentoPorUnidadeEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Declarada a unidade da etapa, só ela vê na lista as bancas da etapa, e a da fase vê as da fase")]
    public async Task UnidadeDeclaradaNaEtapa_CadaUmaVeAsSuas()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CriarAsync(cliente);
        await DeclararAsync(cenario);
        (string daFase, string daEtapa) = await ContasAsync(cenario);

        (await BancasVistasAsync(cenario, daFase)).Should().Contain(cenario.PrimeiraDocumental).And.NotContain(cenario.DaEtapa.BancaId);
        (await BancasVistasAsync(cenario, daEtapa)).Should().Equal(cenario.DaEtapa.BancaId);
    }

    [Fact(DisplayName = "Quem só cuida das bancas da etapa recebe a regra de recurso da fase nula, com o campo presente")]
    public async Task UnidadeDeclaradaNaEtapa_SemARegraDeRecursoDaFase()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CriarAsync(cliente);
        await DeclararAsync(cenario);
        string daEtapa = await ContaAsync(cenario, UnidadesDeTeste.Cga);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.RotaDaLista, daEtapa);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        documento.RootElement.GetProperty("analises").EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("regraDeRecursoDaFase").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact(DisplayName = "Declarada a unidade da etapa, cada unidade consulta e define só o modo das análises de que cuida")]
    public async Task UnidadeDeclaradaNaEtapa_CadaUmaDefineAsSuas()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CriarAsync(cliente);
        await DeclararAsync(cenario);
        (string daFase, string daEtapa) = await ContasAsync(cenario);
        string rotaDaFase = cenario.RotaDaForma(cenario.PrimeiraDocumental);

        (await ConsultarEDefinirAsync(cenario, cenario.RotaDaFormaDaEtapa, daFase)).Should().Equal(HttpStatusCode.NotFound, HttpStatusCode.NotFound);
        (await ConsultarEDefinirAsync(cenario, cenario.RotaDaFormaDaEtapa, daEtapa)).Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK);
        (await ConsultarEDefinirAsync(cenario, rotaDaFase, daEtapa)).Should().Equal(HttpStatusCode.NotFound, HttpStatusCode.NotFound);
        (await ConsultarEDefinirAsync(cenario, rotaDaFase, daFase)).Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Sem unidade declarada na etapa, a da fase vê e define tudo, e a outra unidade recebe não encontrado")]
    public async Task SemUnidadeDeclarada_ValeADaFase()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CriarAsync(cliente);
        (string daFase, string deOutra) = await ContasAsync(cenario);

        (await BancasVistasAsync(cenario, daFase)).Should().Contain([cenario.PrimeiraDocumental, cenario.DaEtapa.BancaId]);
        (await ConsultarEDefinirAsync(cenario, cenario.RotaDaFormaDaEtapa, daFase)).Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK);
        using HttpResponseMessage lista = await cenario.ConsultarAsync(cenario.RotaDaLista, deOutra);
        lista.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ConsultarEDefinirAsync(cenario, cenario.RotaDaFormaDaEtapa, deOutra)).Should().Equal(HttpStatusCode.NotFound, HttpStatusCode.NotFound);
    }

    private Task<CenarioDasFormasDeEncaminhamento> CriarAsync(HttpClient cliente) =>
        CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente, comBancaNaEtapa: true);

    private static async Task DeclararAsync(CenarioDasFormasDeEncaminhamento cenario)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        await ProcessoComUnidadeDasBancas.DeclararUnidadeDasBancasAsync(contexto, cenario.ProcessoId, UnidadesDeTeste.Cga);
    }

    private static async Task<(string Ceps, string Cga)> ContasAsync(CenarioDasFormasDeEncaminhamento cenario) =>
        (await ContaAsync(cenario, UnidadesDeTeste.Ceps), await ContaAsync(cenario, UnidadesDeTeste.Cga));

    private static Task<string> ContaAsync(CenarioDasFormasDeEncaminhamento cenario, UnidadeResponsavelSnapshot unidade) =>
        cenario.ContaNaUnidadeAsync(unidade, PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);

    private static async Task<Guid[]> BancasVistasAsync(CenarioDasFormasDeEncaminhamento cenario, string conta)
    {
        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        return [.. documento.RootElement.GetProperty("analises").EnumerateArray().Select(static analise => analise.GetProperty("bancaDeclaradaId").GetGuid())];
    }

    private static async Task<HttpStatusCode[]> ConsultarEDefinirAsync(CenarioDasFormasDeEncaminhamento cenario, string rota, string conta)
    {
        using HttpResponseMessage consulta = await cenario.ConsultarAsync(rota, conta);
        using HttpResponseMessage definicao = await cenario.EnviarAsync(HttpMethod.Put, rota, conta, static pedido =>
        {
            pedido.Headers.TryAddWithoutValidation("If-Match", "\"0\"");
            pedido.Content = JsonContent.Create(new { formaDeEncaminhamento = "AUTOMATICA" });
        });
        return [consulta.StatusCode, definicao.StatusCode];
    }
}
