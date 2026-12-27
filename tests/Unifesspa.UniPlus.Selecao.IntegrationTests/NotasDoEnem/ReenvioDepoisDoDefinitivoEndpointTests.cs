namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesPorAplicar;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ReenvioDepoisDoDefinitivoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string CalculoDefasado = "uniplus.selecao.classificacao.calculo_defasado";
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "O reenvio depois do cálculo definitivo deixa o cálculo desatualizado")]
    public async Task Reenviar_DepoisDoCalculoDefinitivo_ImpedePublicacaoPorCalculoDesatualizado()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, Marlene, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        await PublicarPreliminarAsync(fixture, host, cenario);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        (await ImpedimentosAsync(host, cenario)).Should().NotContain(CalculoDefasado);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        ConferirResultado(await ReenviarAsync(host, cenario, evento.DecisaoId, Guid.NewGuid().ToString()), "APLICADA");
        (await ImpedimentosAsync(host, cenario)).Should().Contain(CalculoDefasado);
    }

    private static async Task<string?[]> ImpedimentosAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        string rota = $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/produtos-previstos/{HostComCalculoDeTeste.Definitivo.Id}/impedimentos-da-publicacao";
        JsonElement resposta = await CorpoAsync(await ConsultarAsync(host, rota), HttpStatusCode.OK);
        return [.. resposta.GetProperty("impedimentosDaPrimeiraPublicacao").EnumerateArray()
            .Select(static impedimento => impedimento.GetProperty("codigo").GetString())];
    }
}
