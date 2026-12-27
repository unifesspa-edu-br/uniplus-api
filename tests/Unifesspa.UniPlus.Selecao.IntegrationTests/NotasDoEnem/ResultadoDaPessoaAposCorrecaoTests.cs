namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ResultadoDaPessoaAposCorrecaoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task RecursoDeferido_ComNovoCalculoNaoPublicado_MostraResultadoPreliminar()
    {
        Cenario cenario = await _apoio.PrepararComPessoaSemResultadoAsync(comNotaAnterior: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(
            fixture, umaOpcao: true, ajustar: ConfiguracaoComCalculoDeTeste.ComFaltaEmDiaDeProva);
        await PublicarPreliminarAsync(fixture, host, cenario);
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, decisao);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        Guid ato = await ConferirCalculosAsync(cenario);
        await ConferirResultadoPelaRotaAsync(host, cenario, ato);
    }

    private async Task<Guid> ConferirCalculosAsync(Cenario cenario)
    {
        List<CalculoDaClassificacao> calculos = await _apoio.GravadosAsync(cenario);
        calculos.Should().HaveCount(2);
        List<PublicacaoDoCalculo> publicacoes = await _apoio.NoBancoAsync(db => db.PublicacoesDoCalculo.AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == cenario.Processo.ProcessoId).ToListAsync());
        PublicacaoDoCalculo publicada = publicacoes.Should().ContainSingle().Which;
        calculos.Should().ContainSingle(c => c.Id == publicada.CalculoId);
        List<ParticipacaoNoCalculo> participacoes = await _apoio.NoBancoAsync(db => db.Set<ParticipacaoNoCalculo>().AsNoTracking()
            .Include(p => p.Vaga).Include(p => p.Colocacoes).Where(p => p.InscricaoId == cenario.Inscricoes[1]).ToListAsync());
        ConferirParticipacoes(participacoes, publicada.CalculoId);
        return publicada.AtoDoProcessoId;
    }

    private static void ConferirParticipacoes(List<ParticipacaoNoCalculo> participacoes, Guid calculoPublicado)
    {
        participacoes.Should().HaveCount(2);
        ParticipacaoNoCalculo anterior = participacoes.Single(p => p.CalculoId == calculoPublicado);
        ParticipacaoNoCalculo posterior = participacoes.Single(p => p.CalculoId != calculoPublicado);
        ListaDasPessoasDoCurso.SituacaoDe(ListaDasPessoasDoCurso.PessoaDe(anterior, false), true).Should().Be(SituacaoNoCurso.Eliminada);
        posterior.NotaFinal.Should().Be(900m);
        posterior.Vaga.Should().NotBeNull();
        ListaDasPessoasDoCurso.SituacaoDe(ListaDasPessoasDoCurso.PessoaDe(posterior, true), true).Should().Be(SituacaoNoCurso.Classificada);
    }

    private static async Task ConferirResultadoPelaRotaAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid ato)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = PedidoDaPessoa(cenario);
        JsonElement resultado = (await CorpoAsync(await cliente.SendAsync(pedido), HttpStatusCode.OK)).EnumerateArray().Should().ContainSingle().Subject;
        resultado.GetProperty("publicacao").GetProperty("atoId").GetGuid().Should().Be(ato);
        resultado.GetProperty("publicacao").GetProperty("papel").GetProperty("codigo").GetString().Should().Be("PRELIMINAR");
        resultado.GetProperty("participou").GetBoolean().Should().BeTrue();
        JsonElement curso = resultado.GetProperty("cursos").EnumerateArray().Should().ContainSingle().Subject;
        curso.GetProperty("opcao").GetInt32().Should().Be(1);
        curso.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("ELIMINADA");
        curso.GetProperty("modalidadeDaVaga").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static HttpRequestMessage PedidoDaPessoa(Cenario cenario)
    {
        string rota = $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/inscricao/resultados";
        HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(rota, UriKind.Relative));
        InscricaoPelaBordaDeTeste.PrepararRequest(pedido, "resultados-da-inscricao");
        pedido.Headers.Remove(TestAuthHandler.CpfHeader);
        pedido.Headers.Remove(TestAuthHandler.UserIdHeader);
        pedido.Headers.Add(TestAuthHandler.CpfHeader, Pessoas[1].Cpf);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, $"conta-{cenario.Inscricoes[1]:N}");
        pedido.Headers.Add(TestAuthHandler.IssuerHeader, "https://issuer");
        return pedido;
    }
}
