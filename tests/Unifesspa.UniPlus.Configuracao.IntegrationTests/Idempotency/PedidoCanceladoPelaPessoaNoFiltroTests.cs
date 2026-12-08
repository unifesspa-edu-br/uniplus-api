namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Idempotency;

using System.Text;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

[Collection(ConfiguracaoEndpointCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PedidoCanceladoPelaPessoaNoFiltroTests(ConfiguracaoEndpointFixture fixture)
{
    private const string Corpo = """{"resultado":"gravado"}""";

    [Fact(DisplayName = "O cancelamento na ação conserva a resposta e a repetição não executa novamente")]
    public async Task OnResourceExecutionAsync_CancelamentoNaAcao_RepeteResposta()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "cancelamento-na-acao");
        ResourceExecutingContext primeira = cenario.CriarRequisicao();
        using CancellationTokenSource cancelamento = new();
        primeira.HttpContext.RequestAborted = cancelamento.Token;
        Func<Task> executar = () => cenario.Filter.OnResourceExecutionAsync(primeira, () => ResponderAsync(primeira, cancelamento));
        await executar.Should().ThrowAsync<OperationCanceledException>();
        primeira.HttpContext.RequestAborted.Should().Be(cancelamento.Token);
        (await cenario.ConsultarReservaAsync()).Outcome.Should().Be(IdempotencyOutcome.HitMatch);
        await VerificarRepeticaoAsync(cenario);
    }

    [Fact(DisplayName = "O cancelamento durante a serialização MVC conserva o corpo completo")]
    public async Task OnResourceExecutionAsync_CancelamentoNaSerializacao_RepeteResposta()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "cancelamento-na-serializacao");
        ResourceExecutingContext primeira = cenario.CriarRequisicao();
        using CancellationTokenSource conexao = new();
        primeira.HttpContext.RequestAborted = conexao.Token;
        Func<Task> executar = () => cenario.Filter.OnResourceExecutionAsync(primeira, () => SerializarAsync(primeira, conexao));
        await executar.Should().ThrowAsync<OperationCanceledException>();
        await VerificarRepeticaoAsync(cenario);
    }

    [Fact(DisplayName = "O cancelamento depois da cifra não impede a gravação e a repetição")]
    public async Task OnResourceExecutionAsync_CancelamentoDepoisDaCifra_RepeteResposta()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        using CancellationTokenSource conexao = new();
        IUniPlusEncryptionService cifra = new CifraQueCancela(scope.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(), conexao);
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "cancelamento-depois-da-cifra", cifra);
        ResourceExecutingContext primeira = cenario.CriarRequisicao();
        primeira.HttpContext.RequestAborted = conexao.Token;
        Func<Task> executar = () => cenario.Filter.OnResourceExecutionAsync(primeira, () => ResponderSemCancelarAsync(primeira));
        await executar.Should().ThrowAsync<OperationCanceledException>();
        await VerificarRepeticaoAsync(cenario);
    }

    [Fact(DisplayName = "O cancelamento antes da aceitação não reserva a chave")]
    public async Task OnResourceExecutionAsync_CancelamentoAntesDaAceitacao_NaoReserva()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        CenarioDeIdempotencia cenario = new(scope.ServiceProvider, "cancelamento-antes-da-aceitacao");
        ResourceExecutingContext primeira = cenario.CriarRequisicao();
        using CancellationTokenSource conexao = new();
        conexao.Cancel();
        primeira.HttpContext.RequestAborted = conexao.Token;
        Func<Task> executar = () => cenario.Filter.OnResourceExecutionAsync(primeira, () => throw new InvalidOperationException());
        await executar.Should().ThrowAsync<OperationCanceledException>();
        (await cenario.ConsultarReservaAsync()).Outcome.Should().Be(IdempotencyOutcome.Miss);
    }

    private static async Task<ResourceExecutedContext> SerializarAsync(ResourceExecutingContext requisicao, CancellationTokenSource conexao)
    {
        DefinirCabecalhos(requisicao);
        JsonResult resultado = new(new RespostaQueCancela(conexao));
        await resultado.ExecuteResultAsync(requisicao);
        return new ResourceExecutedContext(requisicao, requisicao.Filters);
    }

    private static async Task<ResourceExecutedContext> ResponderSemCancelarAsync(ResourceExecutingContext requisicao)
    {
        DefinirCabecalhos(requisicao);
        await requisicao.HttpContext.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(Corpo), requisicao.HttpContext.RequestAborted);
        return new ResourceExecutedContext(requisicao, requisicao.Filters);
    }

    private static Task<ResourceExecutedContext> ResponderAsync(ResourceExecutingContext requisicao, CancellationTokenSource cancelamento)
    {
        cancelamento.Cancel();
        return ResponderSemCancelarAsync(requisicao);
    }

    private static void DefinirCabecalhos(ResourceExecutingContext requisicao)
    {
        requisicao.HttpContext.Response.StatusCode = StatusCodes.Status201Created;
        requisicao.HttpContext.Response.ContentType = "application/json";
        requisicao.HttpContext.Response.Headers.Location = "/teste/1";
        requisicao.HttpContext.Response.Headers.ETag = "\"1\"";
    }

    private static async Task VerificarRepeticaoAsync(CenarioDeIdempotencia cenario)
    {
        ResourceExecutingContext repeticao = cenario.CriarRequisicao();
        await cenario.Filter.OnResourceExecutionAsync(repeticao, () => throw new InvalidOperationException());
        FileContentResult resposta = repeticao.Result.Should().BeOfType<FileContentResult>().Subject;
        repeticao.HttpContext.Response.StatusCode.Should().Be(StatusCodes.Status201Created);
        Encoding.UTF8.GetString(resposta.FileContents).Should().Be(Corpo);
        repeticao.HttpContext.Response.Headers.Location.ToString().Should().Be("/teste/1");
        repeticao.HttpContext.Response.Headers.ETag.ToString().Should().Be("\"1\"");
        repeticao.HttpContext.Response.Headers["Idempotency-Replayed"].ToString().Should().Be("true");
    }

    public sealed class RespostaQueCancela(CancellationTokenSource conexao)
    {
        public string Resultado
        {
            get
            {
                conexao.Cancel();
                return "gravado";
            }
        }
    }

    private sealed class CifraQueCancela(IUniPlusEncryptionService interna, CancellationTokenSource conexao) : IUniPlusEncryptionService
    {
        public async Task<byte[]> EncryptAsync(string keyName, byte[] plaintext, CancellationToken cancellationToken = default)
        {
            byte[] resultado = await interna.EncryptAsync(keyName, plaintext, cancellationToken);
            conexao.Cancel();
            return resultado;
        }

        public Task<byte[]> DecryptAsync(string keyName, byte[] ciphertext, CancellationToken cancellationToken = default) =>
            interna.DecryptAsync(keyName, ciphertext, cancellationToken);
    }
}
