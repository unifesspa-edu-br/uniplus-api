namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Idempotency;

using System.Diagnostics.CodeAnalysis;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

[Collection(ConfiguracaoEndpointCollection.Name)]
[Trait("Category", "Integration")]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "xUnit collection fixture exige tipo de teste público.")]
public sealed class IdempotencyFilterExceptionTests
{
    private readonly ConfiguracaoEndpointFixture _fixture;

    public IdempotencyFilterExceptionTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "A exceção pendente desfaz a operação e libera a reserva")]
    public async Task OnResourceExecutionAsync_ExcecaoPendente_LiberaReserva()
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "idempotency-filter-exception-test-user");
        ResourceExecutingContext requisicao = cenario.CriarRequisicao();
        await cenario.Filter.OnResourceExecutionAsync(requisicao, () => ExcecaoPendenteAsync(requisicao));
        (await cenario.ConsultarReservaAsync()).Outcome.Should().Be(IdempotencyOutcome.Miss);
    }

    [Fact(DisplayName = "A desconexão não substitui a exceção pendente depois da reversão")]
    public async Task OnResourceExecutionAsync_ExcecaoPendenteComConexaoCancelada_PreservaExcecao()
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "idempotency-filter-exception-cancel-test-user");
        ResourceExecutingContext requisicao = cenario.CriarRequisicao();
        using CancellationTokenSource conexao = new();
        requisicao.HttpContext.RequestAborted = conexao.Token;
        ResourceExecutedContext executado = new(requisicao, requisicao.Filters) { Exception = new InvalidOperationException() };
        await cenario.Filter.OnResourceExecutionAsync(requisicao, () => CancelarAsync(conexao, executado));
        executado.Exception.Should().BeOfType<InvalidOperationException>();
        executado.ExceptionHandled.Should().BeFalse();
        (await cenario.ConsultarReservaAsync()).Outcome.Should().Be(IdempotencyOutcome.Miss);
    }

    private static Task<ResourceExecutedContext> CancelarAsync(CancellationTokenSource conexao, ResourceExecutedContext executado)
    {
        conexao.Cancel();
        return Task.FromResult(executado);
    }

    [Fact(DisplayName =
        "Falha de registrar o acesso libera a reserva: nada foi persistido, e a repetição com a mesma chave executa")]
    public async Task OnResourceExecutionAsync_WithRegistroDeAcessoNaoGravado_ReleasesReservation()
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "idempotency-filter-registro-test-user");
        ResourceExecutingContext requisicao = cenario.CriarRequisicao();
        await cenario.Filter.OnResourceExecutionAsync(requisicao, () => RegistroNaoGravadoAsync(requisicao));
        IdempotencyLookupResult depois = await cenario.ConsultarReservaAsync();
        depois.Outcome.Should().Be(IdempotencyOutcome.Miss, "a chave fica livre para a repetição");
    }

    private static Task<ResourceExecutedContext> ExcecaoPendenteAsync(ResourceExecutingContext requisicao) =>
        Task.FromResult(new ResourceExecutedContext(requisicao, requisicao.Filters)
        {
            Exception = new InvalidOperationException("erro sintético não relacionado a idempotência"),
            ExceptionHandled = false,
        });

    private static Task<ResourceExecutedContext> RegistroNaoGravadoAsync(ResourceExecutingContext requisicao) =>
        Task.FromResult(new ResourceExecutedContext(requisicao, requisicao.Filters)
        {
            Exception = new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("broker fora")),
            ExceptionHandled = false,
        });

}
