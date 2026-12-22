namespace Unifesspa.UniPlus.Host;

using Microsoft.Extensions.Configuration;

using Unifesspa.UniPlus.Autorizacao.API;
using Unifesspa.UniPlus.Configuracao.API;
using Unifesspa.UniPlus.Discentes.API;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Ingresso.API;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.API;

using Wolverine;

public static class ComposicaoDoRoteamentoDasMensagens
{
    public static void Configurar(
        WolverineOptions opcoes, IConfiguration configuracao, Action<WolverineOptions> configurarSelecaoRouting)
    {
        ArgumentNullException.ThrowIfNull(configurarSelecaoRouting);
        MonolitoCodegenRegistration.ConfigurarCodegenWolverine(opcoes);
        SelecaoCodegenRegistration.ConfigurarCodegenWolverine(opcoes);
        ConfiguracaoCodegenRegistration.ConfigurarCodegenWolverine(opcoes);
        AutorizacaoCodegenRegistration.ConfigurarCodegenWolverine(opcoes);
        DiscentesCodegenRegistration.ConfigurarCodegenWolverine(opcoes);
        IngressoCodegenRegistration.ConfigurarCodegenWolverine(opcoes);
        configurarSelecaoRouting(opcoes);
        ConfiguracaoMessagingRegistration.ConfigurarRouting(opcoes);
        AutorizacaoMessagingRegistration.ConfigurarRouting(opcoes);
        EnvioDeEmailServiceCollectionExtensions.ConfigurarRoutingDeEmail(opcoes, configuracao);
    }
}
