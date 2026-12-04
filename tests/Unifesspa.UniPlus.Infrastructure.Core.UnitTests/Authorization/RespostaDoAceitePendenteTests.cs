namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

public sealed class RespostaDoAceitePendenteTests
{
    [Fact]
    public async Task Para_AceitePendente_RespondeComCodigoETextoFixosMesmoQuandoARecusaSeria404()
    {
        IActionResultExecutor<ObjectResult> executor = Substitute.For<IActionResultExecutor<ObjectResult>>();
        ActionContext contexto = Contexto(executor);
        IActionResult resposta = RespostaDoAcesso.Para(
            ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, static () => new NotFoundResult())!;

        await resposta.ExecuteResultAsync(contexto);

        await executor.Received(1).ExecuteAsync(contexto, Arg.Is<ObjectResult>(resultado => ConfereResposta(resultado)));
    }

    private static bool ConfereResposta(ObjectResult resultado) =>
        resultado.StatusCode == StatusCodes.Status403Forbidden
        && resultado.Value is ProblemDetails problema
        && problema.Detail == "Para usar as ações deste perfil, leia e aceite o Termo de Confidencialidade e Responsabilidade. As demais funções do sistema continuam disponíveis."
        && Equals(problema.Extensions["code"], "uniplus.auth.aceite_do_termo_de_confidencialidade_pendente");

    private static ActionContext Contexto(IActionResultExecutor<ObjectResult> executor)
    {
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ProblemType:BaseUri"] = "https://erros.exemplo/" }).Build();
        ServiceCollection servicos = new();
        servicos.AddDomainErrorMapper(configuracao);
        servicos.AddSingleton(executor);
        DefaultHttpContext http = new() { RequestServices = servicos.BuildServiceProvider() };
        return new ActionContext(http, new RouteData(), new ActionDescriptor());
    }
}
