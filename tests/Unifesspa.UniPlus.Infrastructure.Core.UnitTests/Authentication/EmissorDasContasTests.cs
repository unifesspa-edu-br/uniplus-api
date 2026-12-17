namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using AwesomeAssertions;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Authentication;

public sealed class EmissorDasContasTests
{
    [Fact]
    public async Task ObterAsync_SemGerenciadorDeConfiguracao_InformaAutenticacaoNaoConfigurada()
    {
        IOptionsMonitor<JwtBearerOptions> opcoes = Substitute.For<IOptionsMonitor<JwtBearerOptions>>();
        opcoes.Get(JwtBearerDefaults.AuthenticationScheme).Returns(new JwtBearerOptions());
        EmissorDasContas emissor = new(opcoes);

        Func<Task> obter = () => emissor.ObterAsync(CancellationToken.None);

        await obter.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("A autenticação não está configurada; o emissor das contas está indisponível.");
    }

    [Fact]
    public async Task ObterAsync_ConfiguracaoDoJwtBearer_DevolveEmissorPublicado()
    {
        using CancellationTokenSource origem = new();
        CancellationToken cancellationToken = origem.Token;
        IConfigurationManager<OpenIdConnectConfiguration> gerenciador = Substitute.For<IConfigurationManager<OpenIdConnectConfiguration>>();
        gerenciador.GetConfigurationAsync(cancellationToken).Returns(new OpenIdConnectConfiguration { Issuer = "https://emissor.exemplo/realms/teste" });
        IOptionsMonitor<JwtBearerOptions> opcoes = Substitute.For<IOptionsMonitor<JwtBearerOptions>>();
        opcoes.Get(JwtBearerDefaults.AuthenticationScheme).Returns(new JwtBearerOptions { ConfigurationManager = gerenciador });
        EmissorDasContas emissor = new(opcoes);

        string resultado = await emissor.ObterAsync(cancellationToken);

        resultado.Should().Be("https://emissor.exemplo/realms/teste");
        await gerenciador.Received(1).GetConfigurationAsync(cancellationToken);
    }
}
