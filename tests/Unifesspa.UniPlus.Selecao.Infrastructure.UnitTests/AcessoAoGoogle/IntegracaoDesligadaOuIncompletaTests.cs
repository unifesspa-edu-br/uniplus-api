namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

public sealed class IntegracaoDesligadaOuIncompletaTests
{
    private const string Secao = "GoogleWorkspace:";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("false")]
    public async Task SemHabilitar_SobeSemAsDemaisOpcoesENaoChamaOGoogle(string? habilitada)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Configuracao.Clear();
        cenario.Configuracao[$"{Secao}Enabled"] = habilitada;

        await cenario.SubirAsync();
        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.Desligado);
        cenario.Google.Chamadas.Should().BeEmpty();
        cenario.Registros.Todos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("OrganizerEmail")]
    [InlineData("ServiceAccountEmail")]
    [InlineData("Audience")]
    [InlineData("TokenFile")]
    [InlineData("ProxyUrl")]
    public async Task FaltandoUmaOpcao_SobeDesligadaERegistraSoONomeDela(string opcao)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Configuracao.Remove($"{Secao}{opcao}");

        await cenario.SubirAsync();
        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.ConfiguracaoIncompleta);
        cenario.Google.Chamadas.Should().BeEmpty();
        cenario.Registros.Todos.Should().ContainSingle().Which.Nivel.Should().Be(LogLevel.Error);
        cenario.Registros.Texto.Should().EndWith($"Opções não informadas: {Secao}{opcao}");
    }

    [Fact]
    public async Task HabilitadaSemNenhumaOpcao_RegistraTodasAsQueFaltamDeUmaVez()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Configuracao.Clear();
        cenario.Configuracao[$"{Secao}Enabled"] = "true";

        await cenario.SubirAsync();

        cenario.Provedores.GetRequiredService<ConfiguracaoDoAcessoAoGoogle>().OpcoesNaoInformadas.Should().Equal(
            $"{Secao}OrganizerEmail",
            $"{Secao}ServiceAccountEmail",
            $"{Secao}Audience",
            $"{Secao}TokenFile",
            $"{Secao}ProxyUrl");
    }

    [Fact]
    public async Task HabilitacaoMalEscrita_SobeDesligadaSemRegistrarOValor()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Configuracao[$"{Secao}Enabled"] = "sim-senhor";

        await cenario.SubirAsync();
        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.ConfiguracaoIncompleta);
        cenario.Registros.Texto.Should().Contain($"{Secao}Enabled").And.NotContain("sim-senhor");
        cenario.Google.Chamadas.Should().BeEmpty();
    }

    [Fact]
    public async Task SecaoAusente_SobeComIntegracaoDesligada()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Configuracao.Clear();

        await cenario.SubirAsync();
        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.Desligado);
        cenario.Google.Chamadas.Should().BeEmpty();
        cenario.Registros.Todos.Should().BeEmpty();
    }

    [Fact]
    public async Task HabilitacaoComEstruturaDeObjeto_SobeDesligadaERegistraONome()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Configuracao.Remove($"{Secao}Habilitada");
        cenario.Configuracao[$"{Secao}Enabled:item"] = "valor-ficticio";

        await cenario.SubirAsync();
        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.ConfiguracaoIncompleta);
        cenario.Registros.Texto.Should().Contain($"{Secao}Enabled").And.NotContain("valor-ficticio");
        cenario.Google.Chamadas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("GoogleWorkspace")]
    public async Task SecaoComValor_SobeDesligadaERegistraONomeSemOValor(string secao)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Configuracao[secao] = "valor-ficticio-que-nao-deve-aparecer";

        await cenario.SubirAsync();
        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.ConfiguracaoIncompleta);
        cenario.Registros.Todos.Should().ContainSingle().Which.Nivel.Should().Be(LogLevel.Error);
        cenario.Registros.Texto.Should().Contain(secao).And.NotContain("valor-ficticio-que-nao-deve-aparecer")
            .And.NotContain(CenarioDoAcessoAoGoogle.ContaOrganizadora).And.NotContain(CenarioDoAcessoAoGoogle.ContaDeServico)
            .And.NotContain(CenarioDoAcessoAoGoogle.Provedor).And.NotContain(cenario.ArquivoDoToken);
        cenario.Google.Chamadas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("OrganizerEmail")]
    [InlineData("ServiceAccountEmail")]
    [InlineData("Audience")]
    [InlineData("TokenFile")]
    [InlineData("ProxyUrl")]
    public async Task OpcaoComEstruturaDeObjeto_SobeDesligadaERegistraONome(string opcao)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Configuracao.Remove($"{Secao}{opcao}");
        cenario.Configuracao[$"{Secao}{opcao}:item"] = "valor-ficticio-que-nao-deve-aparecer";

        await cenario.SubirAsync();
        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.ConfiguracaoIncompleta);
        cenario.Registros.Texto.Should().Contain($"{Secao}{opcao}").And.NotContain("valor-ficticio-que-nao-deve-aparecer");
        cenario.Google.Chamadas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Audience", "https://outro.example/projects/1")]
    [InlineData("TokenFile", "caminho/relativo")]
    [InlineData("ProxyUrl", "arquivo:///tmp/proxy")]
    [InlineData("ProxyUrl", "http://login:senha@proxy.example:3128")]
    public async Task OpcaoInvalida_DesligaIntegracaoSemRegistrarValor(string opcao, string valor)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Configuracao[$"{Secao}{opcao}"] = valor;

        await cenario.SubirAsync();
        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.ConfiguracaoIncompleta);
        cenario.Registros.Texto.Should().Contain($"{Secao}{opcao}").And.NotContain(valor);
        cenario.Google.Chamadas.Should().BeEmpty();
    }

    [Fact]
    public void RegistroDaSelecao_OfereceOAcessoAoGoogle()
    {
        ServiceCollection servicos = new();

        servicos.AddSelecaoInfrastructure();

        servicos.Should().Contain(static registro => registro.ServiceType == typeof(IAcessoAoGoogle));
    }
}
