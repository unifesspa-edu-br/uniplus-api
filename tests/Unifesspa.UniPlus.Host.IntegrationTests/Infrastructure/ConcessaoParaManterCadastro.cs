namespace Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

internal static class ConcessaoParaManterCadastro
{
    internal static Task ConcederAsync(IServiceProvider services, string conta, PermissaoConfiguracao permissao) =>
        ConcederAsync(services, conta, permissao.Codigo);

    internal static Task ConcederAsync(IServiceProvider services, string conta, string permissao) =>
        ConcessoesDeTeste.ConcederPermissoesAsync(services, conta, permissao);
}
