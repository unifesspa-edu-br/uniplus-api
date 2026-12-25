namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

internal static class PedidosDeTeste
{
    public static Task<Result<string>> PedirAsync(this IServiceProvider servicos, CancellationToken cancellationToken) =>
        servicos.GetRequiredService<IAcessoAoGoogle>()
            .ObterTokenDeAcessoAsync([CenarioDoAcessoAoGoogle.Escopo], cancellationToken);

    public static Task<Result<string>> PedirSemEscopoAsync(this IServiceProvider servicos) =>
        servicos.GetRequiredService<IAcessoAoGoogle>().ObterTokenDeAcessoAsync([], CancellationToken.None);
}
