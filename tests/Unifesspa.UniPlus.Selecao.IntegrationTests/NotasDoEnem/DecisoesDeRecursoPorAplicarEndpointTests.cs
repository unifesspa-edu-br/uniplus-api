namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesPorAplicar;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DecisoesDeRecursoPorAplicarEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "A decisão recente aparece sem dados da pessoa enquanto aguarda aplicação")]
    public async Task Listar_DecisaoRecente_AguardaAplicacao()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        JsonElement linha = (await ListarAsync(host, cenario)).EnumerateArray().Should().ContainSingle().Which;
        linha.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo("decisaoId", "julgamentoId", "decididaEm", "situacao", "causa");
        linha.GetProperty("decisaoId").GetGuid().Should().Be(evento.DecisaoId);
        linha.GetProperty("julgamentoId").GetGuid().Should().Be(evento.JulgamentoId);
        linha.GetProperty("decididaEm").GetDateTimeOffset().Should().Be(evento.DecididaEm.TruncadoEmMicrossegundos());
        linha.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("AGUARDA_APLICACAO_AUTOMATICA");
        linha.GetProperty("causa").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact(DisplayName = "A quantidade por aplicar corresponde à recusa e desaparece após a aplicação")]
    public async Task Listar_AplicacaoConcluida_LiberaCalculo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await PublicarPreliminarAsync(fixture, host, cenario);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        (await ListarAsync(host, cenario)).GetArrayLength().Should().Be(1);
        await ExigirRecusaAsync(host, cenario, 1);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, evento);
        (await ListarAsync(host, cenario)).GetArrayLength().Should().Be(0);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
    }
}
