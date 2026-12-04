namespace Unifesspa.UniPlus.Host.IntegrationTests.BasesLegaisDoFada;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

internal static class ConcessaoParaManterBasesLegais
{
    internal static Task ConcederAsync(IServiceProvider services, string conta) =>
        ConcessoesDeTeste.ConcederPermissoesAsync(services, conta, PermissaoConfiguracao.BaseLegalDoFadaManter.Codigo);
}
