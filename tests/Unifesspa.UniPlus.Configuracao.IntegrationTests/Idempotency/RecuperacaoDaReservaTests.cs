namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Idempotency;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(ConfiguracaoEndpointCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecuperacaoDaReservaTests(ConfiguracaoEndpointFixture fixture)
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Reserva abandonada é recusada antes do prazo e recuperada no limite")]
    public async Task Reserva_Abandonada_RecuperaDepoisDeDoisMinutos()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        RelogioControlado tempo = CriarRelogio();
        EfCoreIdempotencyStore store = CriarStore(scope, tempo);
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "recuperacao", store: store, tempo: tempo);
        Guid antiga = (await cenario.ReservarAsync(store, Inicio, Inicio.AddMinutes(2)))!.Value;
        tempo.ParaNo(Inicio.AddMinutes(2).AddTicks(-10));
        await ConferirRecusaAsync(cenario, cenario.CriarRequisicao(), StatusCodes.Status409Conflict);
        tempo.ParaNo(Inicio.AddMinutes(2));
        ResourceExecutingContext requisicao = cenario.CriarRequisicao();
        await cenario.Filter.OnResourceExecutionAsync(requisicao, () => Task.FromResult(new ResourceExecutedContext(requisicao, requisicao.Filters)));
        await ConferirNovaReservaAsync(cenario, antiga);
    }

    [Fact(DisplayName = "Executor com reserva trocada não executa e não conclui a nova reserva")]
    public async Task Execucao_ReservaTrocada_NaoExecutaNemConclui()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        RelogioControlado tempo = CriarRelogio();
        EfCoreIdempotencyStore store = CriarStore(scope, tempo);
        TrocaDaReservaStore troca = new(store);
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "reserva-trocada", store: troca, tempo: tempo);
        await ConferirRecusaAsync(cenario, cenario.CriarRequisicao(), StatusCodes.Status409Conflict);
        troca.Nova.Should().NotBe(troca.Antiga);
        troca.Prazo.Should().Be(TimeSpan.FromMinutes(2));
        (await store.CompleteAsync(troca.Antiga, 200, null, [1], Inicio.AddDays(1), CancellationToken.None)).Should().Be(0);
        await ConferirReservaSemRespostaAsync(scope, troca.Nova);
    }

    [Fact(DisplayName = "Reserva antiga com validade de 24 horas continua em processamento")]
    public async Task Reserva_ValidadeAnteriorDe24Horas_NaoRecuperaEmDoisMinutos()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        RelogioControlado tempo = CriarRelogio();
        EfCoreIdempotencyStore store = CriarStore(scope, tempo);
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "validade-anterior", store: store, tempo: tempo);
        Guid id = (await cenario.ReservarAsync(store, Inicio, Inicio.AddHours(24)))!.Value;
        tempo.ParaNo(Inicio.AddMinutes(2));
        await ConferirRecusaAsync(cenario, cenario.CriarRequisicao(), StatusCodes.Status409Conflict);
        (await cenario.ConsultarReservaAsync()).Entry!.Id.Should().Be(id);
    }

    [Fact(DisplayName = "Corpo diferente em reserva vencida é recusado sem recuperação")]
    public async Task Reserva_VencidaComCorpoDiferente_RecusaSemRecuperar()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        RelogioControlado tempo = CriarRelogio();
        EfCoreIdempotencyStore store = CriarStore(scope, tempo);
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "corpo-diferente", store: store, tempo: tempo);
        Guid id = (await cenario.ReservarAsync(store, Inicio, Inicio.AddMinutes(2)))!.Value;
        tempo.ParaNo(Inicio.AddMinutes(2));
        await ConferirRecusaAsync(cenario, cenario.CriarRequisicaoComOutroCorpo(), StatusCodes.Status422UnprocessableEntity);
        IdempotencyEntry entrada = await ConsultarReservaAsync(scope, id);
        entrada.Status.Should().Be(IdempotencyStatus.Processing);
    }

    [Fact(DisplayName = "Resposta concluída e vencida com outro corpo permite novo pedido")]
    public async Task Reserva_ConcluidaVencidaComOutroCorpo_ExecutaNovoPedido()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        RelogioControlado tempo = CriarRelogio();
        EfCoreIdempotencyStore store = CriarStore(scope, tempo);
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "concluida-vencida", store: store, tempo: tempo);
        Guid antiga = (await cenario.ReservarAsync(store, Inicio, Inicio.AddMinutes(2)))!.Value;
        (await store.CompleteAsync(antiga, 200, null, [1], Inicio.AddMinutes(2), CancellationToken.None)).Should().Be(1);
        tempo.ParaNo(Inicio.AddMinutes(2));
        ResourceExecutingContext requisicao = cenario.CriarRequisicaoComOutroCorpo();
        bool executou = false;
        await cenario.Filter.OnResourceExecutionAsync(requisicao, () => { executou = true; return Task.FromResult(new ResourceExecutedContext(requisicao, requisicao.Filters)); });
        (await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<IdempotencyEntry>()
            .AsNoTracking().AnyAsync(e => e.Id == antiga)).Should().BeFalse();
        executou.Should().BeTrue();
    }

    private static async Task ConferirNovaReservaAsync(CenarioDeIdempotencia cenario, Guid antiga)
    {
        IdempotencyEntry nova = (await cenario.ConsultarReservaAsync()).Entry!;
        nova.Id.Should().NotBe(antiga);
        nova.Status.Should().Be(IdempotencyStatus.Completed);
    }

    private static async Task ConferirReservaSemRespostaAsync(AsyncServiceScope scope, Guid id)
    {
        IdempotencyEntry entrada = await ConsultarReservaAsync(scope, id);
        entrada.Status.Should().Be(IdempotencyStatus.Processing);
        entrada.ResponseStatus.Should().BeNull();
        entrada.EncryptedResponseBody.Should().BeNull();
    }

    private static Task<IdempotencyEntry> ConsultarReservaAsync(AsyncServiceScope scope, Guid id) =>
        scope.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<IdempotencyEntry>()
            .AsNoTracking().SingleAsync(e => e.Id == id);

    private static RelogioControlado CriarRelogio()
    {
        RelogioControlado tempo = new();
        tempo.ParaNo(Inicio);
        return tempo;
    }

    private static EfCoreIdempotencyStore CriarStore(AsyncServiceScope scope, TimeProvider tempo) =>
        new(scope.ServiceProvider.GetRequiredService<UniPlusDbContext>(), tempo);

    private static async Task ConferirRecusaAsync(CenarioDeIdempotencia cenario, ResourceExecutingContext requisicao, int status)
    {
        await cenario.Filter.OnResourceExecutionAsync(requisicao, () => throw new InvalidOperationException("A operação não deveria executar."));
        requisicao.Result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(status);
    }
}
