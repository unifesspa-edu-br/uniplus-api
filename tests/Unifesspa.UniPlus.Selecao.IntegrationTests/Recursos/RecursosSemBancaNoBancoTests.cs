namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using IMessageBus = Wolverine.IMessageBus;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecursosSemBancaNoBancoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task ListarSemBanca_ComESemEncaminhamento_TrazSomenteOQueEspera()
    {
        await using RecursoSemBancaPeloEndpoint espera = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await using RecursoSemBancaPeloEndpoint encaminhado = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await encaminhado.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        using HttpResponseMessage resposta = await encaminhado.IndicarAsync(encaminhado.BancaId);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        IReadOnlyList<RecursoSemBanca> encontrados = await ListarAsync(null, 10000);
        encontrados.Should().Contain(item => item.JulgamentoId == espera.JulgamentoId);
        encontrados.Should().NotContain(item => item.JulgamentoId == encaminhado.JulgamentoId);
    }

    [Fact]
    public async Task ListarSemBanca_ForaDeChamada_NaoTrazOJulgamento()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        JulgamentoDeRecurso foraDaChamada = await cenario.GravarForaDeChamadaAsync(fixture);
        IReadOnlyList<RecursoSemBanca> encontrados = await ListarAsync(null, 10000);
        encontrados.Should().Contain(item => item.JulgamentoId == cenario.JulgamentoId);
        encontrados.Should().NotContain(item => item.JulgamentoId == foraDaChamada.Id);
    }

    [Fact]
    public async Task ListarSemBanca_ComLimiteEPosicao_ContinuaNaOrdem()
    {
        await using RecursoSemBancaPeloEndpoint primeiro = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await using RecursoSemBancaPeloEndpoint segundo = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        IReadOnlyList<RecursoSemBanca> todos = await ListarAsync(null, 10000);
        todos.Should().Contain(item => item.JulgamentoId == primeiro.JulgamentoId);
        todos.Should().Contain(item => item.JulgamentoId == segundo.JulgamentoId);
        IReadOnlyList<RecursoSemBanca> pagina = await ListarAsync(todos[0].JulgamentoId, 1);
        pagina.Should().ContainSingle().Which.Should().Be(todos[1]);
        (await ListarAsync(todos[^1].JulgamentoId, 1)).Should().BeEmpty();
    }

    [Fact]
    public async Task ConferirRecursos_ModoPassaAAutomatico_EncaminhaQuemEspera()
    {
        await using RecursoSemBancaPeloEndpoint espera = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await using RecursoSemBancaPeloEndpoint encaminhado = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await espera.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        await encaminhado.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        using HttpResponseMessage resposta = await encaminhado.IndicarAsync(encaminhado.BancaId);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await espera.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        await ConferirAsync();
        await EsperaPorCondicao.AguardarAsync(async _ => (await espera.GravadoAsync()).Encaminhamentos.Count == 1,
            TimeSpan.FromSeconds(30), () => Task.FromResult("O recurso continua sem banca."));
        (await encaminhado.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Which.BancaId.Should().Be(encaminhado.BancaId);
    }

    [Fact(DisplayName = "A rotina encaminha o recurso quando a banca só fica composta depois do fim do prazo")]
    public async Task ConferirRecursos_BancaCompostaDepoisDoPrazo_EncaminhaOQueEspera()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture, comBancasCompostas: false);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        using HttpResponseMessage antes = await cenario.EncaminharAsync();
        antes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await antes.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.recurso.sem_banca_apta");
        (await cenario.GravadoAsync()).Encaminhamentos.Should().BeEmpty();

        await cenario.ComporBancaAsync();
        await ConferirAsync();

        await EsperaPorCondicao.AguardarAsync(async _ => (await cenario.GravadoAsync()).Encaminhamentos.Count == 1,
            TimeSpan.FromSeconds(30), () => Task.FromResult("O recurso continua sem banca."));
        EncaminhamentoDoRecurso gravado = (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Subject;
        (gravado.BancaId, gravado.IndicadoPorContaId).Should().Be((cenario.BancaId, null));
    }

    [Fact]
    public async Task ConferirRecursos_ProcessoRetificadoDepoisDaChamada_GuardaAVersaoDaChamada()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.RetificarAsync();
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        await ConferirAsync();
        await EsperaPorCondicao.AguardarAsync(async _ => (await cenario.GravadoAsync()).Encaminhamentos.Count == 1,
            TimeSpan.FromSeconds(30), () => Task.FromResult("O recurso continua sem banca."));
        (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle()
            .Which.VersaoRegenteId.Should().Be(cenario.VersaoDaChamadaId);
    }

    private async Task ConferirAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<ICommandBus>().Send(new ConferirRecursosSemBancaCommand(null));
    }

    [Fact(DisplayName = "A rotina e a unidade gravam um único encaminhamento")]
    public async Task Encaminhar_RotinaEUnidadeAoMesmoTempo_GravaUmaVez()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        await using SessaoQueRetemProcessoOuRascunho trava = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(fixture.ConnectionString, cenario.ProcessoId);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IMessageBus bus = escopo.ServiceProvider.GetRequiredService<IMessageBus>();
        EncaminharRecursoSemBanca mensagem = new(cenario.ProcessoId, cenario.JulgamentoId);
        Task rotina = bus.InvokeAsync(mensagem);
        Task<HttpResponseMessage> unidade = cenario.EncaminharAsync();
        await trava.AguardarOperacoesEsperandoAsync(2);
        await trava.LiberarAsync();
        await rotina;
        using HttpResponseMessage resposta = await unidade;
        await ConferirDisputaAsync(cenario, resposta, bus, mensagem);
    }

    private static async Task ConferirDisputaAsync(RecursoSemBancaPeloEndpoint cenario, HttpResponseMessage resposta,
        IMessageBus bus, EncaminharRecursoSemBanca mensagem)
    {
        resposta.StatusCode.Should().BeOneOf(HttpStatusCode.NoContent, HttpStatusCode.Conflict);
        if (resposta.StatusCode == HttpStatusCode.Conflict) { (await resposta.Content.ReadAsStringAsync()).Should().Contain("ja_encaminhado"); }
        EncaminhamentoDoRecurso gravado = (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Subject;
        await bus.InvokeAsync(mensagem);
        EncaminhamentoDoRecurso depois = (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Subject;
        (depois.Id, depois.BancaId, depois.VersaoRegenteId).Should().Be((gravado.Id, gravado.BancaId, gravado.VersaoRegenteId));
    }

    private async Task<IReadOnlyList<RecursoSemBanca>> ListarAsync(Guid? depoisDe, int limite)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>().ListarSemBancaAsync(depoisDe, limite);
    }
}
