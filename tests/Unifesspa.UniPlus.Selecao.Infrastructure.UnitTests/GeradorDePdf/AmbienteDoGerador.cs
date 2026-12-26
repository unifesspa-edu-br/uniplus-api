namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;

/// <summary>Monta o gerador pelo registro real, com configuração em texto, relógio controlado e todo log capturado.</summary>
internal sealed class AmbienteDoGerador : IDisposable
{
    public const string Endereco = "http://gerador-pdf.exemplo.test:3000";

    private readonly ServiceProvider _provedor;

    private AmbienteDoGerador(RedeSimulada? rede, (string Chave, string? Valor)[] configuracao)
    {
        ServiceCollection servicos = new();
        servicos.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(configuracao.DistinctBy(static item => item.Chave).Select(static item =>
                KeyValuePair.Create($"{GeradorDePdfOptions.SectionName}:{item.Chave}", item.Valor)))
            .Build());
        servicos.AddSingleton<TimeProvider>(Relogio);
        servicos.AddLogging(logs => logs.SetMinimumLevel(LogLevel.Trace).AddProvider(Logs));
        servicos.AddGeradorDePdf();
        TrocarARede(servicos, rede);

        _provedor = servicos.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    public FakeTimeProvider Relogio { get; } = new();

    public LogsDaGeracao Logs { get; } = new();

    public IServiceProvider Servicos => _provedor;

    public IGeradorDePdf Gerador => _provedor.GetRequiredService<IGeradorDePdf>();

    /// <summary>O ambiente com endereço válido e repetição sem espera, para o relógio só andar quando o teste mandar.</summary>
    public static AmbienteDoGerador ComRede(RedeSimulada rede, params (string Chave, string? Valor)[] configuracao) =>
        new(rede,
        [
            .. configuracao,
            (nameof(GeradorDePdfOptions.Endereco), Endereco),
            (nameof(GeradorDePdfOptions.EsperaAntesDeRepetir), "00:00:00"),
        ]);

    public static AmbienteDoGerador SoComConfiguracao(params (string Chave, string? Valor)[] configuracao) => new(null, configuracao);

    public void Dispose()
    {
        _provedor.Dispose();
        Logs.Dispose();
    }

    private static void TrocarARede(IServiceCollection servicos, RedeSimulada? rede)
    {
        if (rede is not null)
        {
            servicos.ConfigureAll<HttpClientFactoryOptions>(opcoes =>
                opcoes.HttpMessageHandlerBuilderActions.Add(construtor => construtor.PrimaryHandler = rede));
        }
    }
}
