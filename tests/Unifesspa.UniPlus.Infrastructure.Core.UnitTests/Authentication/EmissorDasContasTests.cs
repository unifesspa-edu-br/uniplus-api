namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using AwesomeAssertions;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Authentication;

public sealed class EmissorDasContasTests
{
    private const string EnderecoDoServidor = "http://identidade-interna:8080/realms/teste/.well-known/openid-configuration";

    [Fact]
    public async Task ObterAsync_SemGerenciadorDeConfiguracao_InformaAutenticacaoNaoConfigurada()
    {
        IOptionsMonitor<JwtBearerOptions> opcoes = Substitute.For<IOptionsMonitor<JwtBearerOptions>>();
        opcoes.Get(JwtBearerDefaults.AuthenticationScheme).Returns(new JwtBearerOptions());
        EmissorDasContas emissor = new(opcoes, NullLogger<EmissorDasContas>.Instance);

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
        EmissorDasContas emissor = CriarEmissor(gerenciador);

        string resultado = await emissor.ObterAsync(cancellationToken);

        resultado.Should().Be("https://emissor.exemplo/realms/teste");
        await gerenciador.Received(1).GetConfigurationAsync(cancellationToken);
    }

    [Theory(DisplayName = "A falha do servidor de identidade ao entregar a configuração vira a indisponibilidade do emissor, sem causa interna")]
    [MemberData(nameof(FalhasDoServidor))]
    public async Task ObterAsync_ServidorNaoEntregaAConfiguracao_LancaEmissorIndisponivel(Exception falha)
    {
        EmissorDasContas emissor = CriarEmissor(GerenciadorQueFalhaCom(falha));

        Func<Task> obter = () => emissor.ObterAsync(CancellationToken.None);

        EmissorDasContasIndisponivelException lancada = (await obter.Should().ThrowAsync<EmissorDasContasIndisponivelException>()).Which;
        lancada.InnerException.Should().BeNull();
        lancada.ToString().Should().NotContain("identidade-interna");
    }

    [Fact(DisplayName = "O cancelamento pedido por quem chamou segue como cancelamento")]
    public async Task ObterAsync_CancelamentoDeQuemChamou_Propaga()
    {
        using CancellationTokenSource cancelada = new();
        await cancelada.CancelAsync();
        EmissorDasContas emissor = CriarEmissor(GerenciadorQueFalhaCom(new OperationCanceledException(cancelada.Token)));

        Func<Task> obter = () => emissor.ObterAsync(cancelada.Token);

        await obter.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact(DisplayName = "O registro de execução da falha não leva o endereço do servidor de identidade")]
    public async Task ObterAsync_ServidorNaoEntregaAConfiguracao_RegistraSemEndereco()
    {
        ColetorDeRegistros coletor = new();
        using ILoggerFactory fabrica = LoggerFactory.Create(construtor => construtor.AddProvider(coletor));
        InvalidOperationException falha = new($"IDX20803: Unable to obtain configuration from '{EnderecoDoServidor}'.");
        EmissorDasContas emissor = CriarEmissor(GerenciadorQueFalhaCom(falha), fabrica.CreateLogger<EmissorDasContas>());

        Func<Task> obter = () => emissor.ObterAsync(CancellationToken.None);
        await obter.Should().ThrowAsync<EmissorDasContasIndisponivelException>();

        coletor.Linhas.Should().ContainSingle().Which.Should().NotContain("identidade-interna").And.Contain(nameof(InvalidOperationException));
    }

    public static TheoryData<Exception> FalhasDoServidor() =>
    [
        new InvalidOperationException($"IDX20803: Unable to obtain configuration from '{EnderecoDoServidor}'."),
        new HttpRequestException("Connection refused"),
        new TaskCanceledException("O tempo esgotou."),
    ];

    private static IConfigurationManager<OpenIdConnectConfiguration> GerenciadorQueFalhaCom(Exception falha)
    {
        IConfigurationManager<OpenIdConnectConfiguration> gerenciador = Substitute.For<IConfigurationManager<OpenIdConnectConfiguration>>();
        gerenciador.GetConfigurationAsync(Arg.Any<CancellationToken>()).Returns<Task<OpenIdConnectConfiguration>>(_ => throw falha);
        return gerenciador;
    }

    private static EmissorDasContas CriarEmissor(IConfigurationManager<OpenIdConnectConfiguration> gerenciador, ILogger<EmissorDasContas>? registro = null)
    {
        IOptionsMonitor<JwtBearerOptions> opcoes = Substitute.For<IOptionsMonitor<JwtBearerOptions>>();
        opcoes.Get(JwtBearerDefaults.AuthenticationScheme).Returns(new JwtBearerOptions { ConfigurationManager = gerenciador });
        return new EmissorDasContas(opcoes, registro ?? NullLogger<EmissorDasContas>.Instance);
    }
}
