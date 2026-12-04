namespace Unifesspa.UniPlus.Host.IntegrationTests.ReferenciasDemograficas;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

internal static class ConcessaoParaManterReferencias
{
    internal static Task ConcederAsync(IServiceProvider services, string conta) =>
        ConcessoesDeTeste.ConcederPermissoesAsync(services, conta, PermissaoConfiguracao.ReferenciasReservaDemograficaManter.Codigo);
}
