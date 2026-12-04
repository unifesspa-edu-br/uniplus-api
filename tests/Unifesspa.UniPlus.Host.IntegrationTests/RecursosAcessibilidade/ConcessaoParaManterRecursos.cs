namespace Unifesspa.UniPlus.Host.IntegrationTests.RecursosAcessibilidade;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

internal static class ConcessaoParaManterRecursos
{
    internal static Task ConcederAsync(IServiceProvider services, string conta) =>
        ConcessoesDeTeste.ConcederPermissoesAsync(services, conta, PermissaoConfiguracao.RecursosAcessibilidadeManter.Codigo);
}
