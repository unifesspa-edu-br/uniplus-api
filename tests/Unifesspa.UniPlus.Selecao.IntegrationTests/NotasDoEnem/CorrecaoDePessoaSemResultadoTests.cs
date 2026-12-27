namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CorrecaoDePessoaSemResultadoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PessoaSemResultado_RecursoDeferido_EntraNaClassificacaoDefinitiva(bool comNotaAnterior)
    {
        Cenario cenario = await _apoio.PrepararComPessoaSemResultadoAsync(comNotaAnterior);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostQueEliminaPelaFalta();
        await PublicarPreliminarAsync(fixture, host, cenario);
        List<ParticipacaoNoCalculo> antes = await LerParticipacoesAsync(cenario);
        ConferirPreliminar(cenario, antes);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        await ExigirRecusaAsync(host, cenario, 1);
        (await _apoio.GravadosAsync(cenario)).Should().HaveCount(1);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, evento);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        await ConferirDefinitivoFavoravelAsync(cenario, antes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PessoaSemResultado_RecursoIndeferido_ContinuaEliminadaNoDefinitivo(bool comNotaAnterior)
    {
        Cenario cenario = await _apoio.PrepararComPessoaSemResultadoAsync(comNotaAnterior);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostQueEliminaPelaFalta();
        await PublicarPreliminarAsync(fixture, host, cenario);
        List<ParticipacaoNoCalculo> antes = await LerParticipacoesAsync(cenario);
        ConferirPreliminar(cenario, antes);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Desfavoravel);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, evento);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        List<ParticipacaoNoCalculo> depois = await LerParticipacoesAsync(cenario);
        ConferirPreliminarPreservado(cenario, antes, depois);
        ConferirSemResultado(DoOutroCalculo(depois, antes[0].CalculoId).Single(p => p.InscricaoId == cenario.Inscricoes[1]));
    }

    private WebApplicationFactory<HostAssemblyMarker> HostQueEliminaPelaFalta() =>
        HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, ajustar: ConfiguracaoComCalculoDeTeste.ComFaltaEmDiaDeProva);

    private async Task<List<ParticipacaoNoCalculo>> LerParticipacoesAsync(Cenario cenario) =>
        await _apoio.NoBancoAsync(db => db.Set<ParticipacaoNoCalculo>().AsNoTracking()
            .Include(p => p.Edicoes).ThenInclude(e => e.Eliminacoes)
            .Where(p => cenario.Inscricoes.Values.Contains(p.InscricaoId)).ToListAsync());

    private static void ConferirPreliminar(Cenario cenario, List<ParticipacaoNoCalculo> participacoes)
    {
        participacoes.Should().HaveCount(2);
        ConferirSemResultado(participacoes.Single(p => p.InscricaoId == cenario.Inscricoes[1]));
        ParticipacaoNoCalculo primeira = participacoes.Single(p => p.InscricaoId == cenario.Inscricoes[0]);
        primeira.Situacao.Should().Be(SituacaoDaParticipacao.Classificavel);
        primeira.Posicao.Should().Be(1);
        primeira.NotaFinal.Should().NotBeNull();
    }

    private static void ConferirSemResultado(ParticipacaoNoCalculo participacao)
    {
        participacao.Situacao.Should().Be(SituacaoDaParticipacao.Eliminada);
        participacao.Posicao.Should().BeNull();
        participacao.NotaFinal.Should().BeNull();
        participacao.Edicoes.SelectMany(CausaDaEliminacao.Da).Should()
            .Equal(new CausaDaEliminacao(SituacaoDaEdicaoComparada.SemResultado, null));
    }

    private async Task ConferirDefinitivoFavoravelAsync(Cenario cenario, List<ParticipacaoNoCalculo> antes)
    {
        List<ParticipacaoNoCalculo> todas = await LerParticipacoesAsync(cenario);
        ConferirPreliminarPreservado(cenario, antes, todas);
        List<ParticipacaoNoCalculo> definitivo = DoOutroCalculo(todas, antes[0].CalculoId);
        definitivo.Should().HaveCount(2);
        ParticipacaoNoCalculo corrigida = definitivo.Single(p => p.InscricaoId == cenario.Inscricoes[1]);
        corrigida.Situacao.Should().Be(SituacaoDaParticipacao.Classificavel);
        corrigida.Posicao.Should().Be(1);
        corrigida.NotaFinal.Should().Be(900m);
        corrigida.Edicoes.SelectMany(CausaDaEliminacao.Da).Should().BeEmpty();
        ParticipacaoNoCalculo primeira = definitivo.Single(p => p.InscricaoId == cenario.Inscricoes[0]);
        primeira.Posicao.Should().Be(2);
        primeira.NotaFinal.Should().Be(antes.Single(p => p.InscricaoId == cenario.Inscricoes[0]).NotaFinal);
    }

    private static List<ParticipacaoNoCalculo> DoCalculo(List<ParticipacaoNoCalculo> participacoes, Guid calculo) =>
        [.. participacoes.Where(p => p.CalculoId == calculo)];

    private static List<ParticipacaoNoCalculo> DoOutroCalculo(List<ParticipacaoNoCalculo> participacoes, Guid calculo) =>
        [.. participacoes.Where(p => p.CalculoId != calculo)];

    private static void ConferirPreliminarPreservado(Cenario cenario, List<ParticipacaoNoCalculo> antes, List<ParticipacaoNoCalculo> depois)
    {
        List<ParticipacaoNoCalculo> preliminar = DoCalculo(depois, antes[0].CalculoId);
        ConferirPreliminar(cenario, preliminar);
        preliminar.Single(p => p.InscricaoId == cenario.Inscricoes[0]).NotaFinal.Should()
            .Be(antes.Single(p => p.InscricaoId == cenario.Inscricoes[0]).NotaFinal);
    }
}
