namespace Unifesspa.UniPlus.Host.IntegrationTests.CondicoesAtendimento;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

internal static class ConcessaoParaManterCondicoes
{
    internal static Task ConcederAsync(IServiceProvider services, string conta) =>
        ConcessoesDeTeste.ConcederPermissoesAsync(services, conta, PermissaoConfiguracao.CondicoesAtendimentoManter.Codigo);
}
