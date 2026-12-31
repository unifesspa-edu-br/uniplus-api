namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class GravacaoDaDiscussaoEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Fact]
    public async Task Definir_GravacaoMudou_AtualizaSomenteSessaoFutura()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture, porVideoconferencia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar, PermissaoSelecao.BancasDesignar);
        Guid futura = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);
        Guid iniciada = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);
        await AgendaDasBancasNoBancoDeTeste.ComecarAsync(agenda.Cenario.Contexto, iniciada);
        await DefinirAsync(agenda);
        SessaoAgendada[] sessoes = await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking()
            .Where(s => s.Id == futura || s.Id == iniciada).ToArrayAsync();
        sessoes.Single(s => s.Id == futura).Salas!.Revisao.Should().Be(2);
        sessoes.Single(s => s.Id == iniciada).Salas!.Revisao.Should().Be(1);
    }

    [Fact]
    public async Task Definir_SessaoPresencial_NaoCriaSalas()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar, PermissaoSelecao.BancasDesignar);
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);
        await DefinirAsync(agenda);
        (await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking().SingleAsync(s => s.Id == sessao)).Salas.Should().BeNull();
    }

    [Fact]
    public async Task Definir_SessaoQueFicouSemPessoas_NaoRecriaSalas()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture, porVideoconferencia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar, PermissaoSelecao.BancasDesignar);
        Guid origem = await TransferirUnicaPessoaAsync(agenda);
        SessaoAgendada antes = await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking().SingleAsync(s => s.Id == origem);
        await DefinirAsync(agenda);
        SessaoAgendada depois = await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking().SingleAsync(s => s.Id == origem);
        antes.Salas!.Canceladas.Should().BeTrue();
        depois.Salas!.Revisao.Should().Be(antes.Salas.Revisao);
        depois.Salas.Entrevista.Situacao.Should().Be(antes.Salas.Entrevista.Situacao);
        depois.Salas.Discussao.Situacao.Should().Be(antes.Salas.Discussao.Situacao);
    }

    private static async Task<Guid> TransferirUnicaPessoaAsync(AgendaPelaRotaDeTeste agenda)
    {
        Guid convocacao = (await agenda.NovaConvocacaoAsync()).Id;
        Guid origem = await agenda.AgendarAsync(convocacao, porVideoconferencia: true);
        Guid participacao = await agenda.Cenario.Contexto.ParticipantesDaSessao.AsNoTracking()
            .Where(p => p.SessaoId == origem).Select(p => p.Id).SingleAsync();
        DateTimeOffset inicio = AgendaPelaRotaDeTeste.Inicio.AddHours(2);
        using HttpResponseMessage resposta = await agenda.GravarAsync(AgendaPelaRotaDeTeste.Sessoes, new
        {
            chamadaId = agenda.ChamadaId,
            inicio,
            termino = inicio.AddHours(1),
            local = (string?)null,
            participantes = new[] { new { convocacaoId = convocacao, participacaoAnteriorId = participacao } },
        });
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return origem;
    }

    private static async Task DefinirAsync(AgendaPelaRotaDeTeste agenda)
    {
        string rota = $"/api/selecao/processos-seletivos/{agenda.Cenario.ProcessoId}/fases/{agenda.Banca.FaseId}"
            + $"/etapas/{agenda.Banca.EtapaId}/bancas/{agenda.Banca.BancaId}/parametros-da-entrevista";
        using HttpResponseMessage resposta = await agenda.EnviarAsync(HttpMethod.Put, rota,
            new { duracaoEmMinutos = 20, discussaoGravada = false }, pedido => pedido.Headers.TryAddWithoutValidation("If-Match", "\"0\""));
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }
}
