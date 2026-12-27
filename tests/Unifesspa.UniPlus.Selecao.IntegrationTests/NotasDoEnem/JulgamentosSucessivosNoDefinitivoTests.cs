namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class JulgamentosSucessivosNoDefinitivoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task JulgamentoSeguinteIndeferido_DefinitivoMantemANotaDeferidaEOAnteriorNaoMuda()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await PublicarPreliminarAsync(fixture, host, cenario);
        Guid preliminar = (await ParticipacoesAsync(_apoio, cenario)).First().CalculoId;
        JulgamentoDeRecurso primeiro = await JulgarAsync(host, cenario, 900m, SentidoDoMotivo.Favoravel);
        JulgamentoDeRecurso antes = await LerJulgamentoAsync(host, primeiro);
        JulgamentoDeRecurso segundo = await JulgarAsync(host, cenario, 100m, SentidoDoMotivo.Desfavoravel, primeiro);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        await ConferirDefinitivoAsync(cenario, preliminar);
        JulgamentoDeRecurso depois = await LerJulgamentoAsync(host, primeiro);
        ConferirJulgamentoPreservado(antes, depois);
        await ConferirJulgamentoDesfavoravelAsync(host, primeiro, segundo);
    }

    private async Task<JulgamentoDeRecurso> JulgarAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario,
        decimal nota, SentidoDoMotivo sentido, JulgamentoDeRecurso? anterior = null)
    {
        NotaInformadaNaProposta[] notas = [.. AreaDoEnem.Todas.Select(area =>
            new NotaInformadaNaProposta(ProcessoDoEnemPublicadoDeTeste.Edicao, area, nota, SituacaoDaProvaNoEnem.Presente))];
        JulgamentoDeRecurso julgamento = await DecisaoDeRecursoSobreNotaDeTeste.MontarAsync(
            fixture, host, cenario, cenario.Inscricoes[1], notas, sentido, anterior);
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        DecisaoDeRecursoSobreNotaEvent evento = await DecisaoDeRecursoSobreNotaDeTeste.GravarAsync(escopo.ServiceProvider, julgamento);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, evento);
        return julgamento;
    }

    private static async Task<JulgamentoDeRecurso> LerJulgamentoAsync(WebApplicationFactory<HostAssemblyMarker> host, JulgamentoDeRecurso julgamento)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        JulgamentoDeRecurso? lido = await escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>()
            .ObterAsync(julgamento.ProcessoSeletivoId, julgamento.EncaminhamentoAtual!.BancaId, julgamento.Id);
        lido.Should().NotBeNull();
        return lido!;
    }

    private async Task ConferirDefinitivoAsync(Cenario cenario, Guid preliminar)
    {
        ParticipacaoNoCalculo resultado = await _apoio.NoBancoAsync(db => db.Set<ParticipacaoNoCalculo>().AsNoTracking()
            .SingleAsync(p => p.InscricaoId == cenario.Inscricoes[1] && p.CalculoId != preliminar));
        resultado.NotaFinal.Should().Be(900m);
    }

    private static void ConferirJulgamentoPreservado(JulgamentoDeRecurso antes, JulgamentoDeRecurso depois)
    {
        depois.Should().BeEquivalentTo(antes);
    }

    private static async Task ConferirJulgamentoDesfavoravelAsync(WebApplicationFactory<HostAssemblyMarker> host,
        JulgamentoDeRecurso primeiro, JulgamentoDeRecurso segundo)
    {
        JulgamentoDeRecurso segundoLido = await LerJulgamentoAsync(host, segundo);
        segundoLido.AnteriorId.Should().Be(primeiro.Id);
        segundoLido.Decisao.Should().NotBeNull();
        segundoLido.Decisao!.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
    }
}
