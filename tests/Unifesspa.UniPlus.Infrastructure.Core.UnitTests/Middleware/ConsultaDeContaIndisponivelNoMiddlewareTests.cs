namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Middleware;

public sealed class ConsultaDeContaIndisponivelNoMiddlewareTests
{
    [Fact(DisplayName = "A falha da consulta de contas responde 503 com o código e o título do contrato, sem dado do provedor")]
    public async Task InvokeAsync_ContasIndisponiveis_Responde503ComCodigoDoContrato()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ => throw new ContasIndisponiveisException());

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        using JsonDocument corpo = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        corpo.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.banca.consulta_de_conta_indisponivel");
        corpo.RootElement.GetProperty("title").GetString().Should().Be("Consulta de conta indisponível");
        corpo.RootElement.GetProperty("detail").GetString().Should().Be("A consulta de conta não pôde ser concluída agora. Tente novamente em instantes.");
    }
}
