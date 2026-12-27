namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>
/// A banca decide enquanto o consumidor recebe outro recurso da mesma pessoa contra a mesma decisão. Os dois travam o processo, em
/// conexões diferentes, e qualquer que seja o primeiro o recurso novo fica em um julgamento ainda sem decisão.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecursoDuranteADecisaoTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "O recurso recebido antes da decisão entra no julgamento, e a decisão que esperava por ele é recusada até haver outra proposta")]
    public async Task RecursoPrimeiro_ADecisaoERecusada()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, materia: TipoMotivoDeDecisao.AnaliseDocumental);
        (Guid proposta, Guid motivo, RecursoApresentado novo) = await ComDecisaoPorTomarERecursoNovoAsync(cenario);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await using ConsumoDoRecursoApresentado consumo = await IniciarConsumoAsync(escopo.ServiceProvider);
        await consumo.ConsumirAsync(novo);
        Task<HttpResponseMessage> decisao = cenario.DecidirAsync(cenario.Presidencia, proposta, motivo);
        await consumo.AguardarOutraSessaoEsperandoAsync();

        await consumo.ConfirmarAsync();

        await ExigirRecusaAsync(decisao, HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.VotoSemProposta);
        await ExigirOsDoisRecursosSemDecisaoNaMesmaBancaAsync(cenario, novo);
    }

    private static async Task ExigirOsDoisRecursosSemDecisaoNaMesmaBancaAsync(CenarioDaVotacaoPelaApi cenario, RecursoApresentado novo)
    {
        JulgamentoDeRecurso gravado = await cenario.JulgamentoGravadoAsync();
        (gravado.Decisao, gravado.Recursos.Count, gravado.Encaminhamentos.Count).Should().Be((null, 2, 2));
        gravado.Recursos.Should().Contain(recurso => recurso.DecisaoRecorridaId == novo.Decisoes[0].Id);
        gravado.EncaminhamentoAtual!.BancaId.Should().Be(cenario.Banca.BancaId, "a mesma banca julga de novo, com os dois recursos");
    }

    [Fact(DisplayName = "O recurso recebido depois da decisão, que esperava por ela, abre o julgamento seguinte, e a decisão gravada não muda")]
    public async Task DecisaoPrimeiro_ORecursoAbreOSeguinte()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, materia: TipoMotivoDeDecisao.AnaliseDocumental);
        (Guid proposta, Guid motivo, RecursoApresentado novo) = await ComDecisaoPorTomarERecursoNovoAsync(cenario);
        await using SessaoQueRetemProcessoOuRascunho trava = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(fixture.ConnectionString, cenario.Processo.ProcessoId);
        Task<HttpResponseMessage> decisao = cenario.DecidirAsync(cenario.Presidencia, proposta, motivo);
        await trava.AguardarOperacaoEsperandoAsync();
        Task consumo = ConsumirEConfirmarAsync(novo);
        await trava.AguardarOperacoesEsperandoAsync(2);

        await trava.LiberarAsync();

        JsonElement recibo = await LerAsync(decisao, HttpStatusCode.Created);
        await consumo;
        await ExigirDecisaoMantidaERecursoNoSeguinteAsync(cenario, recibo, novo);
    }

    private async Task ExigirDecisaoMantidaERecursoNoSeguinteAsync(CenarioDaVotacaoPelaApi cenario, JsonElement recibo, RecursoApresentado novo)
    {
        JulgamentoDeRecurso decidido = await cenario.JulgamentoGravadoAsync();
        (decidido.Decisao!.Id, decidido.Recursos.Count).Should().Be((recibo.GetProperty("id").GetGuid(), 1));
        (await RecursosDoJulgamentoSeguinteAsync(decidido.Id)).Should().Equal(novo.Decisoes[0].Id);
    }

    /// <summary>
    /// Uma proposta aprovada, à espera da decisão, e outro recurso da mesma pessoa, já apresentado e ainda não recebido pelo
    /// consumidor. O prazo do recurso novo também já terminou, para que não seja o prazo a recusar a decisão.
    /// </summary>
    private async Task<(Guid Proposta, Guid Motivo, RecursoApresentado Novo)> ComDecisaoPorTomarERecursoNovoAsync(CenarioDaVotacaoPelaApi cenario)
    {
        Guid proposta = await cenario.ProporEAprovarAsync();
        Guid motivo = await cenario.EscolherMotivoAsync();
        RecursoApresentado novo = await JulgamentoComRecursoNoBanco.RecorrerDeNovoAsync(
            fixture.Factory.Services, cenario.Processo, cenario.Julgamento, DateTimeOffset.UtcNow.AddMinutes(-30));
        return (proposta, motivo, novo);
    }

    private async Task ConsumirEConfirmarAsync(RecursoApresentado recurso)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await using ConsumoDoRecursoApresentado consumo = await IniciarConsumoAsync(escopo.ServiceProvider);
        await consumo.ConsumirAsync(recurso);
        await consumo.ConfirmarAsync();
    }

    private static Task<ConsumoDoRecursoApresentado> IniciarConsumoAsync(IServiceProvider servicos) => ConsumoDoRecursoApresentado.IniciarAsync(
        servicos.GetRequiredService<UniPlusDbContext>(), servicos.GetRequiredService<IJulgamentosDeRecurso>(), servicos.GetRequiredService<IRegistroCodecsEnvelope>());

    /// <summary>As decisões recorridas que o julgamento aberto depois do informado, e ainda sem decisão, reúne.</summary>
    private async Task<IEnumerable<Guid>> RecursosDoJulgamentoSeguinteAsync(Guid decididoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        JulgamentoDeRecurso seguinte = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().JulgamentosDeRecurso.AsNoTracking()
            .Include(static julgamento => julgamento.Recursos)
            .SingleAsync(julgamento => julgamento.AnteriorId == decididoId && julgamento.Decisao == null);
        return seguinte.Recursos.Select(static recurso => recurso.DecisaoRecorridaId);
    }
}
