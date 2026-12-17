namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

internal sealed class EmissorDasContas(IOptionsMonitor<JwtBearerOptions> opcoes) : IEmissorDasContas
{
    public async Task<string> ObterAsync(CancellationToken cancellationToken)
    {
        JwtBearerOptions autenticacao = opcoes.Get(JwtBearerDefaults.AuthenticationScheme);
        IConfigurationManager<OpenIdConnectConfiguration> gerenciador = autenticacao.ConfigurationManager
            ?? throw new InvalidOperationException("A autenticação não está configurada; o emissor das contas está indisponível.");
        OpenIdConnectConfiguration configuracao = await gerenciador.GetConfigurationAsync(cancellationToken).ConfigureAwait(false);
        return configuracao.Issuer;
    }
}
