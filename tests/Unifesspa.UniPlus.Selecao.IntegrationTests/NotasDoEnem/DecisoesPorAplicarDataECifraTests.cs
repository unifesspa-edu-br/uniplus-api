namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesAlteradas;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesPorAplicar;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DecisoesPorAplicarDataECifraTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "A decisão antiga precisa de ação quando a aplicação não foi confirmada")]
    public async Task Listar_DecisaoAntiga_ExigeAcao()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarAsync(fixture, host, cenario, 0);
        await using WebApplicationFactory<HostAssemblyMarker> hostComRelogio = host.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new RelogioAdiantado()))));
        JsonElement linha = (await ListarAsync(hostComRelogio, cenario)).EnumerateArray().Should().ContainSingle().Which;
        linha.GetProperty("decisaoId").GetGuid().Should().Be(decisao.DecisaoId);
        ConferirSituacao(linha, "PRECISA_DE_ACAO", "APLICACAO_NAO_CONFIRMADA");
    }

    [Fact(DisplayName = "Uma proposta com cifra danificada não impede a consulta da outra decisão")]
    public async Task Listar_UmaPropostaDanificada_InformaFalhaEOutraDecisao()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent danificada = await CriarAsync(fixture, host, cenario, 0);
        DecisaoDeRecursoSobreNotaEvent integra = await CriarAsync(fixture, host, cenario, 1);
        await EstragarPropostaAsync(fixture, danificada.DecisaoId);
        JsonElement[] linhas = [.. (await ListarAsync(host, cenario)).EnumerateArray()];
        linhas.Should().HaveCount(2);
        ConferirSituacao(linhas.Single(x => x.GetProperty("decisaoId").GetGuid() == danificada.DecisaoId), "PRECISA_DE_ACAO", "FALHA_TECNICA");
        JsonElement normal = linhas.Single(x => x.GetProperty("decisaoId").GetGuid() == integra.DecisaoId);
        normal.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("AGUARDA_APLICACAO_AUTOMATICA");
        normal.GetProperty("causa").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact(DisplayName = "Decisões no mesmo instante aparecem uma por página na ida e na volta")]
    public async Task Listar_MesmoInstante_PaginaSemPerderDecisoes()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent primeira = await CriarAsync(fixture, host, cenario, 0);
        DecisaoDeRecursoSobreNotaEvent segunda = await CriarAsync(fixture, host, cenario, 1);
        await MudarDataAsync(fixture, segunda.DecisaoId, primeira.DecididaEm);
        await ConferirPaginasAsync(host, cenario, primeira.DecisaoId, segunda.DecisaoId);
    }

    private static async Task ConferirPaginasAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid primeira, Guid segunda)
    {
        using HttpResponseMessage inicio = await ConsultarAsync(host, Rota(cenario) + "?limit=1");
        using HttpResponseMessage seguinte = await ConsultarAsync(host, LinkDePaginacao.Proximo(inicio)!);
        using HttpResponseMessage volta = await ConsultarAsync(host, LinkDePaginacao.Anterior(seguinte)!);
        Guid idInicio = await IdDaPaginaAsync(inicio);
        Guid idSeguinte = await IdDaPaginaAsync(seguinte);
        Guid idVolta = await IdDaPaginaAsync(volta);
        new[] { idInicio, idSeguinte }.Should().BeEquivalentTo([primeira, segunda]);
        idVolta.Should().Be(idInicio);
    }

    private static async Task<Guid> IdDaPaginaAsync(HttpResponseMessage resposta) =>
        (await CorpoAsync(resposta, HttpStatusCode.OK)).EnumerateArray().Should().ContainSingle().Which.GetProperty("decisaoId").GetGuid();

    internal static void ConferirSituacao(JsonElement linha, string situacao, string causa)
    {
        linha.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be(situacao);
        linha.GetProperty("causa").GetProperty("codigo").GetString().Should().Be(causa);
    }

    private sealed class RelogioAdiantado : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow.AddMinutes(6);
    }
}
