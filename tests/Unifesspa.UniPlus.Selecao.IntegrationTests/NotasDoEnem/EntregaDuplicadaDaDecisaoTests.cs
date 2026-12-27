namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using Wolverine;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DefinicaoDaEntregaDuplicadaDaDecisao
{
    public const string Name = "entrega-duplicada-da-decisao";
}

[Collection(DefinicaoDaEntregaDuplicadaDaDecisao.Name)]
[Trait("Category", "Integration")]
public sealed class EntregaDuplicadaDaDecisaoTests(CascadingFixture fixture) : IClassFixture<CascadingFixture>
{
    [Fact]
    public async Task MesmaDecisaoEntregueDuasVezesPelaFila_GravaUmaCorrecao()
    {
        Cenario cenario = await new ApoioDoCalculoPelaRota(fixture).PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        await fixture.Factory.Services.GetRequiredService<IHost>().StopAsync();
        await EntregarAsync(host, decisao);
        await EntregarAsync(host, decisao);
        await ConferirGravacaoAsync(host, decisao);
    }

    private static Task EntregarAsync(WebApplicationFactory<HostAssemblyMarker> host, DecisaoDeRecursoSobreNotaEvent decisao) =>
        EsperaPelaDecisaoSobreNota.ConsumindoAsync(host, decisao.JulgamentoId, () => PublicarAsync(host, decisao));

    private static async Task PublicarAsync(WebApplicationFactory<HostAssemblyMarker> host, DecisaoDeRecursoSobreNotaEvent decisao)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(decisao);
    }

    private static async Task ConferirGravacaoAsync(WebApplicationFactory<HostAssemblyMarker> host, DecisaoDeRecursoSobreNotaEvent decisao)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.Set<AvaliacaoDaEtapa>().CountAsync(a => a.DecisaoId == decisao.DecisaoId)).Should().Be(1);
        (await banco.Set<OrigemDeDecisaoDeRecursoDaNota>().CountAsync(o => o.DecisaoId == decisao.DecisaoId)).Should().Be(5);
        (await banco.Set<DecisaoComNotaProcessada>().CountAsync(p => p.DecisaoId == decisao.DecisaoId)).Should().Be(1);
        (await banco.Set<OrigemDeDecisaoDeRecursoDaNota>().Where(o => o.DecisaoId == decisao.DecisaoId)
            .Select(o => o.ItemCodigo).ToListAsync()).Should().BeEquivalentTo(AreaDoEnem.Todas);
    }
}
