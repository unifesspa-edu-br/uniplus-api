namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>A configuração nunca impede a subida: sem endereço, ou recusada, a consulta fica desligada.</summary>
public sealed class ConfiguracaoDaApiAcademicaTests
{
    private const string RegraDoEndereco = "precisa ser uma URL absoluta https; http só é aceito para localhost, 127.0.0.1 ou ::1.";
    private const string Prefixo = "A consulta do vínculo ativo na API acadêmica ficou desligada, porque a configuração não foi aceita. ";

    private static readonly string[] TodasAsFalhas =
    [
        "ApiAcademica:TimeoutTotalEmSegundos precisa ser um número inteiro.",
        $"ApiAcademica:BaseUrl {RegraDoEndereco}",
        $"ApiAcademica:OAuth:TokenEndpoint {RegraDoEndereco}",
        "ApiAcademica:OAuth:ClientId é obrigatório.",
        "ApiAcademica:OAuth:ClientSecret é obrigatório.",
        "ApiAcademica:OAuth:Scope é obrigatório.",
        "ApiAcademica:TimeoutPorTentativaEmSegundos precisa ser maior que zero e não passar do tempo total.",
        "ApiAcademica:OAuth:MargemDeRenovacaoEmSegundos precisa ser maior que zero.",
    ];

    private static readonly VinculosNaoObtidos Desligada = new(MotivoDaConsultaNaoObtida.Desligada);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Subida_SemEndereco_FicaDesligadaSemErro(string? endereco)
    {
        using CenarioDaApiAcademica cenario = Cenario(
            ("BaseUrl", endereco), ("TimeoutTotalEmSegundos", "doze"), ("OAuth:TokenEndpoint", ""), ("OAuth:Scope", ""));

        await SubirAsync(cenario);

        cenario.Registros.Mensagens.Should().NotContain(mensagem => mensagem.Nivel >= LogLevel.Warning);
        (await cenario.ConsultarUmaPessoaAsync()).Should().Be(Desligada);
        cenario.Rede.Recebidas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("BaseUrl", "http://academico.exemplo.test", RegraDoEndereco)]
    [InlineData("BaseUrl", "academico.exemplo.test", RegraDoEndereco)]
    [InlineData("OAuth:TokenEndpoint", "http://keycloak.exemplo.test/token", RegraDoEndereco)]
    [InlineData("OAuth:TokenEndpoint", "/token-relativo", RegraDoEndereco)]
    [InlineData("OAuth:TokenEndpoint", "", RegraDoEndereco)]
    [InlineData("OAuth:ClientId", "", "é obrigatório.")]
    [InlineData("OAuth:ClientSecret", " ", "é obrigatório.")]
    [InlineData("OAuth:Scope", "", "é obrigatório.")]
    [InlineData("OAuth:MargemDeRenovacaoEmSegundos", "0", "precisa ser maior que zero.")]
    [InlineData("OAuth:MargemDeRenovacaoEmSegundos", "trinta", "precisa ser um número inteiro.")]
    [InlineData("TimeoutTotalEmSegundos", "86401", "precisa estar entre 1 e 86400.")]
    [InlineData("TimeoutTotalEmSegundos", "", "precisa ser um número inteiro.")]
    [InlineData("TimeoutPorTentativaEmSegundos", "0", "precisa ser maior que zero e não passar do tempo total.")]
    [InlineData("TimeoutPorTentativaEmSegundos", "13", "precisa ser maior que zero e não passar do tempo total.")]
    [InlineData("TimeoutPorTentativaEmSegundos", "5,5", "precisa ser um número inteiro.")]
    public async Task Subida_OpcaoRecusada_RegistraONomeEFicaDesligada(string opcao, string valor, string regra)
    {
        using CenarioDaApiAcademica cenario = Cenario((opcao, valor));

        await SubirAsync(cenario);

        ErrosRegistrados(cenario).Should().Equal($"{Prefixo}ApiAcademica:{opcao} {regra}");
        (await cenario.ConsultarUmaPessoaAsync()).Should().Be(Desligada);
        cenario.Rede.Recebidas.Should().BeEmpty();
    }

    [Fact]
    public async Task Subida_VariasOpcoesRecusadas_RegistraTodasDeUmaVezESemOsValores()
    {
        using CenarioDaApiAcademica cenario = Cenario(
            ("BaseUrl", "http://valor-recusado.test"), ("OAuth:TokenEndpoint", "valor-recusado"), ("OAuth:ClientId", ""),
            ("OAuth:ClientSecret", ""), ("OAuth:Scope", ""), ("timeouttotalemsegundos", "valor-recusado"),
            ("TimeoutPorTentativaEmSegundos", "-1"), ("OAuth:MargemDeRenovacaoEmSegundos", "-1"));

        await SubirAsync(cenario);

        ErrosRegistrados(cenario).Should().Equal(Prefixo + string.Join(' ', TodasAsFalhas));
        cenario.Registros.Mensagens.Should().NotContain(mensagem => mensagem.Texto.Contains("valor-recusado"));
    }

    [Theory]
    [InlineData("https://academico.exemplo.test")]
    [InlineData("http://localhost:5400")]
    [InlineData("http://127.0.0.1:5400")]
    [InlineData("http://[::1]:5400")]
    public async Task Subida_EnderecoAceito_LigaAConsultaSemErro(string endereco)
    {
        using CenarioDaApiAcademica cenario = Cenario(("BaseUrl", endereco));

        await SubirAsync(cenario);

        ErrosRegistrados(cenario).Should().BeEmpty();
        using IServiceScope escopo = cenario.Servico<IServiceScopeFactory>().CreateScope();
        escopo.ServiceProvider.GetRequiredService<IConsultaDoVinculoAtivo>()
            .Should().BeOfType<Infrastructure.ApiAcademica.ConsultaDoVinculoNaApiAcademica>();
    }

    [Fact]
    public async Task ClientesHttp_NaoSeguemRedirecionamento()
    {
        List<HttpMessageHandler> criados = [];
        using CenarioDaApiAcademica cenario = new(
            (_, _) => Task.FromResult(CenarioDaApiAcademica.NinguemComVinculo()),
            ajustar: servicos => servicos.ConfigureAll<HttpClientFactoryOptions>(http =>
                http.HttpMessageHandlerBuilderActions.Add(construtor => criados.Add(construtor.PrimaryHandler))));

        await cenario.ConsultarUmaPessoaAsync();

        criados.Should().HaveCount(2).And.AllBeOfType<HttpClientHandler>();
        criados.Cast<HttpClientHandler>().Should().OnlyContain(cliente => !cliente.AllowAutoRedirect);
    }

    private static CenarioDaApiAcademica Cenario(params (string Opcao, string? Valor)[] alteracoes)
    {
        Dictionary<string, string?> opcoes = CenarioDaApiAcademica.OpcoesValidas();
        foreach ((string opcao, string? valor) in alteracoes)
        {
            opcoes[$"ApiAcademica:{opcao}"] = valor;
        }

        return new CenarioDaApiAcademica(_ => CenarioDaApiAcademica.NinguemComVinculo(), opcoes);
    }

    private static async Task SubirAsync(CenarioDaApiAcademica cenario)
    {
        foreach (IHostedService servico in cenario.Servico<IEnumerable<IHostedService>>())
        {
            await servico.StartAsync(CancellationToken.None);
        }
    }

    private static IEnumerable<string> ErrosRegistrados(CenarioDaApiAcademica cenario) =>
        cenario.Registros.Mensagens.Where(mensagem => mensagem.Nivel == LogLevel.Error).Select(mensagem => mensagem.Texto);
}
