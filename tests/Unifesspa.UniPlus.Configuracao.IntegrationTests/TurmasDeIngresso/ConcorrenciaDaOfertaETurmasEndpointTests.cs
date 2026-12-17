namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso.ApoioDosEndpointsDeTurmaDeIngresso;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ConcorrenciaDaOfertaETurmasEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    private readonly ApoioDosEndpointsDeTurmaDeIngresso _apoio = new(fixture);

    [Fact]
    public async Task Cadastrar_MesmoNomeNoPeriodoEmConcorrencia_UmaTurmaEGravada()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        HttpResponseMessage[] respostas = await DisputarAsync(ofertaId,
            () => _apoio.CadastrarAsync(ofertaId, Corpo(numero: 1, nome: "Entrada")),
            () => _apoio.CadastrarAsync(ofertaId, Corpo(numero: 2, nome: "entrada")));
        using HttpResponseMessage primeira = respostas[0];
        using HttpResponseMessage segunda = respostas[1];
        respostas.Select(r => r.StatusCode).Should().BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.Conflict]);
        HttpResponseMessage recusa = respostas.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        (_, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(recusa);
        erros.Should().ContainSingle().Which.Should().Be(("nome", Codigo("nome_ja_em_uso_no_periodo")));
        (await _apoio.TurmasDaListaAsync(ofertaId)).Should().ContainSingle();
    }

    [Fact]
    public async Task AlterarVagasECadastrarTurma_OperacoesConcorrentes_RespeitamLimite()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(30);
        HttpResponseMessage[] respostas = await DisputarAsync(ofertaId,
            () => _apoio.CadastrarAsync(ofertaId, Corpo(vagas: 20)),
            () => AlterarVagasAsync(ofertaId));
        using HttpResponseMessage turma = respostas[0];
        using HttpResponseMessage oferta = respostas[1];
        await ConferirResultadoDaDisputaAsync(turma, oferta);
        await ConferirVagasPersistidasAsync(ofertaId);
    }

    private async Task<HttpResponseMessage[]> DisputarAsync(Guid ofertaId, Func<Task<HttpResponseMessage>> primeira, Func<Task<HttpResponseMessage>> segunda)
    {
        await using TravaDaLinhaDoItem trava = await TravaDaLinhaDoItem.TravarAsync(fixture.Factory, "OFERTA_DE_CURSO", ofertaId);
        Task<HttpResponseMessage> um = primeira();
        Task<HttpResponseMessage> outro = segunda();
        await trava.EsperarNaFilaAsync(Task.WhenAny(um, outro), 2);
        await trava.LiberarAsync();
        return await Task.WhenAll(um, outro);
    }

    private async Task<HttpResponseMessage> AlterarVagasAsync(Guid ofertaId)
    {
        Dictionary<string, object?> corpo = ApoioDosEndpointsDeOfertaCurso.CorpoDeAtualizacaoCom(ofertaId, ("vagasAnuaisAutorizadas", 10));
        using HttpClient cliente = fixture.Factory.CreateClient();
        return await ApoioDosEndpointsDeOfertaCurso.EnviarPutAdmin(cliente, ofertaId, corpo);
    }

    private static async Task ConferirResultadoDaDisputaAsync(HttpResponseMessage turma, HttpResponseMessage oferta)
    {
        bool turmaCriada = turma.StatusCode == HttpStatusCode.Created;
        turma.StatusCode.Should().Be(turmaCriada ? HttpStatusCode.Created : HttpStatusCode.UnprocessableEntity);
        oferta.StatusCode.Should().Be(turmaCriada ? HttpStatusCode.UnprocessableEntity : HttpStatusCode.NoContent);
        HttpResponseMessage recusa = turmaCriada ? oferta : turma;
        (_, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(recusa);
        (string Campo, string Codigo) esperado = turmaCriada
            ? ("vagasAnuaisAutorizadas", "uniplus.configuracao.oferta_curso.vagas_anuais_abaixo_das_turmas")
            : ("totalDeVagas", Codigo("vagas_do_ano_acima_das_autorizadas"));
        erros.Should().ContainSingle().Which.Should().Be(esperado);
    }

    private async Task ConferirVagasPersistidasAsync(Guid ofertaId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OfertaCurso oferta = await banco.Set<OfertaCurso>().Include(o => o.TurmasDeIngresso).SingleAsync(o => o.Id == ofertaId);
        oferta.VagasAnuaisAutorizadas.Should().NotBeNull();
        oferta.TurmasDeIngresso.Sum(t => t.TotalDeVagas).Should().BeLessThanOrEqualTo(oferta.VagasAnuaisAutorizadas!.Value);
    }

}
