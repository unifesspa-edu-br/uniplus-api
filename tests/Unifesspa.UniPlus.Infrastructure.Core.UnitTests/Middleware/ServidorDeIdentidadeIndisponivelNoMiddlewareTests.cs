namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Middleware;

public sealed class ServidorDeIdentidadeIndisponivelNoMiddlewareTests
{
    [Fact(DisplayName = "O servidor de identidade sem responder responde 503 com o código e o texto do contrato, sem endereço do servidor")]
    public async Task InvokeAsync_EmissorIndisponivel_Responde503ComCodigoDoContrato()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ => throw new EmissorDasContasIndisponivelException());

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        using JsonDocument corpo = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        corpo.RootElement.GetProperty("code").GetString().Should().Be("uniplus.auth.servidor_de_identidade.indisponivel");
        corpo.RootElement.GetProperty("title").GetString().Should().Be("Não foi possível conferir os assinantes agora");
        corpo.RootElement.GetProperty("detail").GetString().Should().Be(
            "O servidor de identidade não respondeu e as contas dos assinantes não puderam ser conferidas. Nenhuma alteração foi gravada. Tente de novo em instantes.");
    }
}
