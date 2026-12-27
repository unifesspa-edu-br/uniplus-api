namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CorrecaoDeRecursoECalculoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task DecisaoFavoravelPorAplicar_RecusaDefinitivoEDepoisMudaAClassificacao()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await PublicarPreliminarAsync(fixture, host, cenario);
        List<ParticipacaoNoCalculo> antes = await ParticipacoesAsync(_apoio, cenario);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        await ExigirRecusaAsync(host, cenario, 1);
        (await _apoio.GravadosAsync(cenario)).Should().HaveCount(1, "a recusa não deve gravar outro cálculo");
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, evento);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        await ConferirClassificacoesAsync(cenario, antes);
    }

    [Fact]
    public async Task AplicacaoDesfeita_ApenasADecisaoContinuaPorAplicar()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        await AplicarEDesfazerAsync(host, evento);
        await ConferirEfeitosAsync(host, evento, avaliacoes: 0, lancamentos: 0, processadas: 0, pendentes: 1);
        await ExigirRecusaAsync(host, cenario, 1);
        (await _apoio.GravadosAsync(cenario)).Should().BeEmpty("a decisão continua por aplicar");
    }

    [Fact]
    public async Task MesmoEventoDuasVezes_GravaUmaAplicacao()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, evento);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, evento);
        await ConferirEfeitosAsync(host, evento, avaliacoes: 1, lancamentos: 5, processadas: 1, pendentes: 0);
    }

    [Fact]
    public async Task DecisaoDesfavoravel_RecusaAteProcessarEMantemAsNotas()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await PublicarPreliminarAsync(fixture, host, cenario);
        List<ParticipacaoNoCalculo> antes = await ParticipacoesAsync(_apoio, cenario);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Desfavoravel);
        await ExigirRecusaAsync(host, cenario, 1);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, evento);
        await ConferirEfeitosAsync(host, evento, avaliacoes: 0, lancamentos: 0, processadas: 1, pendentes: 0);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        List<ParticipacaoNoCalculo> depois = await ParticipacoesAsync(_apoio, cenario);
        CompararNotasEPosicoes(antes, depois.Where(p => p.CalculoId != antes[0].CalculoId));
    }

    private static async Task AplicarEDesfazerAsync(WebApplicationFactory<HostAssemblyMarker> host, DecisaoDeRecursoSobreNotaEvent evento)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        await AplicarAsync(servicos, evento);
        (await db.Set<DecisaoComNotaProcessada>().CountAsync(p => p.DecisaoId == evento.DecisaoId)).Should().Be(1);
        (await db.Set<AvaliacaoDaEtapa>().CountAsync(a => a.DecisaoId == evento.DecisaoId)).Should().Be(1);
        (await db.Set<OrigemDeDecisaoDeRecursoDaNota>().CountAsync(l => l.DecisaoId == evento.DecisaoId)).Should().Be(5);
        await transacao.RollbackAsync();
    }

    private static async Task ConferirEfeitosAsync(WebApplicationFactory<HostAssemblyMarker> host, DecisaoDeRecursoSobreNotaEvent evento,
        int avaliacoes, int lancamentos, int processadas, int pendentes)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        (await db.Set<AvaliacaoDaEtapa>().CountAsync(a => a.DecisaoId == evento.DecisaoId)).Should().Be(avaliacoes);
        (await db.Set<OrigemDeDecisaoDeRecursoDaNota>().CountAsync(l => l.DecisaoId == evento.DecisaoId)).Should().Be(lancamentos);
        (await db.Set<DecisaoComNotaProcessada>().CountAsync(p => p.DecisaoId == evento.DecisaoId)).Should().Be(processadas);
        (await servicos.GetRequiredService<ILeitorDasCorrecoesDoRecurso>().ContarPorAplicarAsync(evento.ProcessoSeletivoId, default)).Should().Be(pendentes);
        if (lancamentos == 5)
            (await db.Set<OrigemDeDecisaoDeRecursoDaNota>().Where(l => l.DecisaoId == evento.DecisaoId)
                .Select(l => l.ItemCodigo).ToListAsync()).Should().BeEquivalentTo(AreaDoEnem.Todas);
    }

    private async Task ConferirClassificacoesAsync(Cenario cenario, List<ParticipacaoNoCalculo> antes)
    {
        List<ParticipacaoNoCalculo> todas = await ParticipacoesAsync(_apoio, cenario);
        CompararNotasEPosicoes(antes, todas.Where(p => p.CalculoId == antes[0].CalculoId));
        ParticipacaoNoCalculo anterior = antes.Single(p => p.InscricaoId == cenario.Inscricoes[0]);
        ParticipacaoNoCalculo depois = todas.Single(p => p.InscricaoId == cenario.Inscricoes[0] && p.CalculoId != anterior.CalculoId);
        anterior.Posicao.Should().Be(1);
        depois.Posicao.Should().Be(2, "a outra inscrição passou à frente com a nota corrigida");
        todas.Single(p => p.InscricaoId == cenario.Inscricoes[1] && p.CalculoId == depois.CalculoId).NotaFinal.Should().Be(900m);
    }

    private static void CompararNotasEPosicoes(IEnumerable<ParticipacaoNoCalculo> antes, IEnumerable<ParticipacaoNoCalculo> depois) =>
        depois.Select(p => (p.InscricaoId, p.Posicao, p.NotaFinal)).Should()
            .BeEquivalentTo(antes.Select(p => (p.InscricaoId, p.Posicao, p.NotaFinal)), "o cálculo deve conservar as notas e posições");
}
