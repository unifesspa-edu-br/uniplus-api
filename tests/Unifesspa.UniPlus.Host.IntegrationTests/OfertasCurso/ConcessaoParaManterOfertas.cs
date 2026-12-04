namespace Unifesspa.UniPlus.Host.IntegrationTests.OfertasCurso;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

internal static class ConcessaoParaManterOfertas
{
    internal static Task ConcederAsync(IServiceProvider services, string conta) =>
        ConcessoesDeTeste.ConcederPermissoesAsync(services, conta, PermissaoConfiguracao.OfertasCursoManter.Codigo);
}
