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
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ModalidadeAposRecursoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task RecursoDeferido_MantemModalidadeDaInscricaoERegistraModalidadeCalculada()
    {
        Cenario cenario = await PrepararComCotasAsync();
        string[] declaradas = await ModalidadesDaInscricaoAsync(cenario);
        declaradas.Should().Equal("AC", "LI_EP");
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await PublicarPreliminarAsync(fixture, host, cenario);
        Guid preliminar = (await ParticipacoesAsync(_apoio, cenario)).First().CalculoId;
        await ConferirPreliminarAsync(cenario, preliminar);
        (await ModalidadesDaInscricaoAsync(cenario)).Should().Equal(declaradas);
        await ProcessarDecisaoEConferirModalidadesAsync(host, cenario, declaradas);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        (await ModalidadesDaInscricaoAsync(cenario)).Should().Equal(declaradas);
        await ConferirResultadoAsync(cenario, preliminar);
    }

    private async Task<Cenario> PrepararComCotasAsync()
    {
        Guid[] ofertas = [Guid.CreateVersion7(), Guid.CreateVersion7()];
        ProcessoDoEnemPublicadoDeTeste.Publicado processo = await ProcessoDoEnemPublicadoDeTeste.SemearEPublicarComCotasAsync(fixture, ofertas, vagasPorOferta: 16);
        Cenario cenario = await _apoio.PrepararAsync(processo: processo, modalidades: new Dictionary<int, string[]> { [1] = ["AC", "LI_EP"] });
        await _apoio.ImportarLinhasAsync(cenario,
            ArquivoDoInepSintetico.Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"]),
            ArquivoDoInepSintetico.Linha(Pessoas[1], 2, ["500", "500", "500", "500", "500"]));
        await _apoio.ConfirmarNoBancoAsync(cenario);
        return cenario;
    }

    private async Task ProcessarDecisaoEConferirModalidadesAsync(WebApplicationFactory<HostAssemblyMarker> host,
        Cenario cenario, string[] declaradas)
    {
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        (await ModalidadesDaInscricaoAsync(cenario)).Should().Equal(declaradas);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, decisao);
        (await ModalidadesDaInscricaoAsync(cenario)).Should().Equal(declaradas);
    }

    private async Task ConferirPreliminarAsync(Cenario cenario, Guid calculo)
    {
        ParticipacaoNoCalculo antes = await ResultadoAsync(cenario, calculo);
        antes.NotaFinal.Should().Be(500m);
        antes.Vaga.Should().NotBeNull();
        antes.Vaga!.ModalidadeDaVaga.Should().Be("LI_EP");
        antes.Vaga.ModalidadeUtilizada.Should().Be("LI_EP");
    }

    private async Task<string[]> ModalidadesDaInscricaoAsync(Cenario cenario)
    {
        ComprovanteInscricao comprovante = await _apoio.NoBancoAsync(db => db.ComprovantesInscricao.AsNoTracking()
            .SingleAsync(c => c.InscricaoId == cenario.Inscricoes[1] && c.ConvocacaoId == null));
        comprovante.Modalidades.Should().NotBeNull();
        return [.. comprovante.Modalidades!.Select(m => m.Codigo)];
    }

    private async Task ConferirResultadoAsync(Cenario cenario, Guid preliminar)
    {
        ParticipacaoNoCalculo resultado = await _apoio.NoBancoAsync(db => db.Set<ParticipacaoNoCalculo>().AsNoTracking()
            .Include(p => p.Vaga).SingleAsync(p => p.InscricaoId == cenario.Inscricoes[1] && p.CalculoId != preliminar));
        resultado.NotaFinal.Should().Be(900m);
        resultado.Posicao.Should().Be(1);
        resultado.Vaga.Should().NotBeNull();
        resultado.Vaga!.ModalidadeDaVaga.Should().Be("AC");
        resultado.Vaga.ModalidadeUtilizada.Should().Be("AC");
    }

    private Task<ParticipacaoNoCalculo> ResultadoAsync(Cenario cenario, Guid calculo) =>
        _apoio.NoBancoAsync(db => db.Set<ParticipacaoNoCalculo>().AsNoTracking()
            .Include(p => p.Vaga).SingleAsync(p => p.InscricaoId == cenario.Inscricoes[1] && p.CalculoId == calculo));
}
