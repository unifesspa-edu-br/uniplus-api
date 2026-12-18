namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

internal sealed partial class EmissorDasContas(IOptionsMonitor<JwtBearerOptions> opcoes, ILogger<EmissorDasContas> logger) : IEmissorDasContas
{
    public async Task<string> ObterAsync(CancellationToken cancellationToken)
    {
        JwtBearerOptions autenticacao = opcoes.Get(JwtBearerDefaults.AuthenticationScheme);
        IConfigurationManager<OpenIdConnectConfiguration> gerenciador = autenticacao.ConfigurationManager
            ?? throw new InvalidOperationException("A autenticação não está configurada; o emissor das contas está indisponível.");
        OpenIdConnectConfiguration configuracao = await ObterConfiguracaoAsync(gerenciador, cancellationToken).ConfigureAwait(false);
        return configuracao.Issuer;
    }

    // O cancelamento pedido por quem chamou segue como cancelamento; o tempo esgotado do cliente HTTP também chega como
    // cancelamento, mas sem que o pedido de quem chamou tenha sido cancelado.
    private async Task<OpenIdConnectConfiguration> ObterConfiguracaoAsync(
        IConfigurationManager<OpenIdConnectConfiguration> gerenciador, CancellationToken cancellationToken)
    {
        try
        {
            return await gerenciador.GetConfigurationAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception falha) when (EhFalhaDoServidor(falha, cancellationToken))
        {
            LogFalhaAoObterAConfiguracao(logger, falha.GetType().Name);
            throw new EmissorDasContasIndisponivelException();
        }
    }

    private static bool EhFalhaDoServidor(Exception falha, CancellationToken cancellationToken) =>
        falha switch
        {
            OperationCanceledException => !cancellationToken.IsCancellationRequested,
            InvalidOperationException or HttpRequestException => true,
            _ => false,
        };

    [LoggerMessage(Level = LogLevel.Warning, Message = "O servidor de identidade não entregou a configuração do emissor das contas. Falha={Falha}")]
    private static partial void LogFalhaAoObterAConfiguracao(ILogger logger, string falha);
}
