namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Authentication;

public sealed class ContasPorCpfOptionsValidatorTests
{
    private static readonly ContasPorCpfOptions Validas = new()
    {
        BaseUrl = "https://identidade.exemplo",
        CaminhoDaConsulta = "/realms/teste/contas-por-cpf",
        TokenEndpoint = "https://identidade.exemplo/token",
        ClientId = "cliente-de-teste",
        ClientSecret = "segredo-de-teste",
        TempoMaximoDeEsperaEmSegundos = 5,
        MargemDeRenovacaoDoTokenEmSegundos = 30,
    };

    [Fact(DisplayName = "Sem endereço base a consulta está desligada e nada mais é conferido")]
    public void Validate_SemEnderecoBase_Aceita()
    {
        ValidateOptionsResult resultado = Validar(new ContasPorCpfOptions());

        resultado.Succeeded.Should().BeTrue();
    }

    [Fact(DisplayName = "Opções completas e válidas são aceitas")]
    public void Validate_OpcoesCompletas_Aceita()
    {
        Validar(Validas).Succeeded.Should().BeTrue();
    }

    [Fact(DisplayName = "Habilitada e sem mais nada, informa todas as falhas de uma vez")]
    public void Validate_SoComEnderecoBase_InformaTodasAsFalhas()
    {
        ValidateOptionsResult resultado = Validar(new ContasPorCpfOptions { BaseUrl = "https://identidade.exemplo" });

        resultado.Failures.Should().HaveCount(6)
            .And.Contain(falha => falha.Contains("TokenEndpoint", StringComparison.Ordinal))
            .And.Contain(falha => falha.Contains("CaminhoDaConsulta", StringComparison.Ordinal))
            .And.Contain(falha => falha.Contains("ClientId", StringComparison.Ordinal))
            .And.Contain(falha => falha.Contains("ClientSecret", StringComparison.Ordinal))
            .And.Contain(falha => falha.Contains("TempoMaximoDeEsperaEmSegundos", StringComparison.Ordinal))
            .And.Contain(falha => falha.Contains("MargemDeRenovacaoDoTokenEmSegundos", StringComparison.Ordinal));
    }

    [Theory(DisplayName = "Endereço base que não é URL https absoluta é recusado")]
    [InlineData("identidade.exemplo")]
    [InlineData("ftp://identidade.exemplo")]
    [InlineData("/so/o/caminho")]
    [InlineData("http://servidor-externo")]
    [InlineData("http://servidor-externo:8080")]
    [InlineData("http://localhost.exemplo")]
    [InlineData("http://10.0.0.5")]
    public void Validate_EnderecoBaseInvalido_Recusa(string baseUrl)
    {
        ValidateOptionsResult resultado = Validar(Copiar(baseUrl: baseUrl));

        resultado.Failures.Should().ContainSingle().Which.Should().Contain("BaseUrl");
    }

    [Theory(DisplayName = "Endereço do token que não é URL https absoluta é recusado")]
    [InlineData("identidade.exemplo/token")]
    [InlineData("ftp://identidade.exemplo/token")]
    [InlineData("http://servidor-externo/token")]
    [InlineData("http://localhost.exemplo/token")]
    public void Validate_EnderecoDoTokenInvalido_Recusa(string tokenEndpoint)
    {
        ValidateOptionsResult resultado = Validar(Copiar(tokenEndpoint: tokenEndpoint));

        resultado.Failures.Should().ContainSingle().Which.Should().Contain("TokenEndpoint");
    }

    [Theory(DisplayName = "Endereço de máquina local pode usar http, para desenvolvimento")]
    [InlineData("http://localhost:8080")]
    [InlineData("http://LOCALHOST")]
    [InlineData("http://127.0.0.1:8080")]
    [InlineData("http://[::1]:8080")]
    [InlineData("https://localhost:8443")]
    public void Validate_EnderecosDeMaquinaLocal_Aceita(string endereco)
    {
        Validar(Copiar(baseUrl: endereco, tokenEndpoint: endereco + "/token")).Succeeded.Should().BeTrue();
    }

    [Theory(DisplayName = "A recusa por endereço sem TLS não repete o endereço nem o segredo")]
    [InlineData("http://servidor-externo")]
    [InlineData("http://usuario:senha-que-nao-pode-aparecer@servidor-externo")]
    public void Validate_EnderecoSemTls_MensagemNaoTrazOEnderecoNemOSegredo(string endereco)
    {
        ValidateOptionsResult resultado = Validar(Copiar(baseUrl: endereco, tokenEndpoint: endereco));

        resultado.Failures.Should().HaveCount(2)
            .And.OnlyContain(falha => !falha.Contains("servidor-externo", StringComparison.Ordinal)
                && !falha.Contains("senha-que-nao-pode-aparecer", StringComparison.Ordinal)
                && !falha.Contains(Validas.ClientSecret, StringComparison.Ordinal));
    }

    [Theory(DisplayName = "Caminho da consulta sem barra inicial, com parâmetros ou com destino de outro servidor é recusado")]
    [InlineData("realms/teste")]
    [InlineData("/realms/teste?cpf=1")]
    [InlineData("/realms/teste#parte")]
    [InlineData("//outro.exemplo/realms")]
    [InlineData(" ")]
    public void Validate_CaminhoInvalido_Recusa(string caminho)
    {
        ValidateOptionsResult resultado = Validar(Copiar(caminho: caminho));

        resultado.Failures.Should().ContainSingle().Which.Should().Contain("CaminhoDaConsulta");
    }

    [Theory(DisplayName = "Tempo de espera e margem de renovação precisam ser maiores que zero")]
    [InlineData(0, 30)]
    [InlineData(-1, 30)]
    [InlineData(5, 0)]
    [InlineData(5, -1)]
    public void Validate_TemposNaoPositivos_Recusa(int espera, int margem)
    {
        ValidateOptionsResult resultado = Validar(Copiar(espera: espera, margem: margem));

        resultado.Failures.Should().ContainSingle();
    }

    private static ValidateOptionsResult Validar(ContasPorCpfOptions opcoes) =>
        new ContasPorCpfOptionsValidator().Validate(name: null, opcoes);

    private static ContasPorCpfOptions Copiar(string? baseUrl = null, string? caminho = null, string? tokenEndpoint = null, int? espera = null, int? margem = null) => new()
    {
        BaseUrl = baseUrl ?? Validas.BaseUrl,
        CaminhoDaConsulta = caminho ?? Validas.CaminhoDaConsulta,
        TokenEndpoint = tokenEndpoint ?? Validas.TokenEndpoint,
        ClientId = Validas.ClientId,
        ClientSecret = Validas.ClientSecret,
        TempoMaximoDeEsperaEmSegundos = espera ?? Validas.TempoMaximoDeEsperaEmSegundos,
        MargemDeRenovacaoDoTokenEmSegundos = margem ?? Validas.MargemDeRenovacaoDoTokenEmSegundos,
    };
}
