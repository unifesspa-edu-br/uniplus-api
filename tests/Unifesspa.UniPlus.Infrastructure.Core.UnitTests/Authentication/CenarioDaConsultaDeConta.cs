namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Authentication;

/// <summary>
/// A consulta de conta montada pelo registro real, com a rede, o emissor e o relógio simulados e todo o registro de
/// execução coletado.
/// </summary>
internal sealed class CenarioDaConsultaDeConta : IDisposable
{
    internal const string BaseUrl = "https://identidade.exemplo";
    internal const string Caminho = "/realms/teste/contas-por-cpf";
    internal const string EnderecoDoToken = "https://identidade.exemplo/realms/teste/protocol/openid-connect/token";
    internal const string Segredo = "segredo-de-teste";
    internal const string Emissor = "https://identidade.exemplo/realms/teste";

    private readonly ServiceProvider _provedor;

    private CenarioDaConsultaDeConta(ServiceProvider provedor, ManipuladorDeRespostasSimulado rede, ColetorDeRegistros registros, FakeTimeProvider relogio, IEmissorDasContas emissor)
    {
        _provedor = provedor;
        Rede = rede;
        Registros = registros;
        Relogio = relogio;
        EmissorSimulado = emissor;
    }

    internal ManipuladorDeRespostasSimulado Rede { get; }

    internal ColetorDeRegistros Registros { get; }

    internal FakeTimeProvider Relogio { get; }

    internal IEmissorDasContas EmissorSimulado { get; }

    internal IContasPorCpf Consulta => _provedor.GetRequiredService<IContasPorCpf>();

    internal TokenDeServicoDasContas Token => _provedor.GetRequiredService<TokenDeServicoDasContas>();

    internal static Dictionary<string, string?> OpcoesValidas() => new()
    {
        ["ContasPorCpf:BaseUrl"] = BaseUrl,
        ["ContasPorCpf:CaminhoDaConsulta"] = Caminho,
        ["ContasPorCpf:TokenEndpoint"] = EnderecoDoToken,
        ["ContasPorCpf:ClientId"] = "cliente-de-teste",
        ["ContasPorCpf:ClientSecret"] = Segredo,
        ["ContasPorCpf:TempoMaximoDeEsperaEmSegundos"] = "5",
        ["ContasPorCpf:MargemDeRenovacaoDoTokenEmSegundos"] = "30",
    };

    internal static CenarioDaConsultaDeConta Criar(Dictionary<string, string?>? opcoes = null)
    {
        ManipuladorDeRespostasSimulado rede = new(EnderecoDoToken);
        ColetorDeRegistros registros = new();
        FakeTimeProvider relogio = new(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
        IEmissorDasContas emissor = Substitute.For<IEmissorDasContas>();
        emissor.ObterAsync(Arg.Any<CancellationToken>()).Returns(Emissor);

        ServiceCollection servicos = MontarServicos(opcoes ?? OpcoesValidas(), registros, relogio, emissor);
        SubstituirRedeDosClientes(servicos, rede);

        return new CenarioDaConsultaDeConta(servicos.BuildServiceProvider(), rede, registros, relogio, emissor);
    }

    private static ServiceCollection MontarServicos(
        Dictionary<string, string?> opcoes, ColetorDeRegistros registros, FakeTimeProvider relogio, IEmissorDasContas emissor)
    {
        ServiceCollection servicos = new();
        servicos.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(opcoes).Build());
        servicos.AddLogging(construtor => construtor.SetMinimumLevel(LogLevel.Trace).AddProvider(registros));
        servicos.AddSingleton<TimeProvider>(relogio);
        servicos.AddSingleton(emissor);
        servicos.AddContasPorCpf();
        return servicos;
    }

    internal T Servico<T>()
        where T : notnull => _provedor.GetRequiredService<T>();

    internal HttpClient ClienteDeControle() => _provedor.GetRequiredService<IHttpClientFactory>().CreateClient("controle");

    public void Dispose() => _provedor.Dispose();

    private static void SubstituirRedeDosClientes(ServiceCollection servicos, ManipuladorDeRespostasSimulado rede)
    {
        servicos.AddHttpClient("controle").ConfigurePrimaryHttpMessageHandler(() => rede);
        servicos.AddHttpClient(ContasPorCpfNoKeycloak.NomeDoClienteHttp).ConfigurePrimaryHttpMessageHandler(() => rede);
        servicos.AddHttpClient(TokenDeServicoDasContas.NomeDoClienteHttp).ConfigurePrimaryHttpMessageHandler(() => rede);
    }
}
