namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using System.Globalization;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Lê a configuração da API acadêmica uma vez e, quando a aplicação sobe, registra como erro o que não foi aceito. A
/// aplicação sobe mesmo assim: as opções entregues ficam vazias, e a consulta, desligada.
/// </summary>
internal sealed partial class ConferenciaDaApiAcademicaNaSubida : IHostedService, IOptions<ApiAcademicaOptions>
{
    private static readonly string[] OpcoesNumericas =
        ["TimeoutTotalEmSegundos", "TimeoutPorTentativaEmSegundos", "OAuth:MargemDeRenovacaoEmSegundos"];

    private readonly ILogger<ConferenciaDaApiAcademicaNaSubida> _logger;
    private readonly IReadOnlyList<string> _falhas;

    public ConferenciaDaApiAcademicaNaSubida(IConfiguration configuracao, ILogger<ConferenciaDaApiAcademicaNaSubida> logger)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(logger);

        IConfigurationSection secao = configuracao.GetSection(ApiAcademicaOptions.SectionName);
        string[] foraDoFormato = [.. OpcoesNumericas.Where(opcao => EhNumeroMalEscrito(secao[opcao]))];
        ApiAcademicaOptions lidas = LerSem(foraDoFormato, secao);

        _logger = logger;
        _falhas = lidas.EstaHabilitada
            ? [.. foraDoFormato.Select(DescreverNumeroMalEscrito), .. ApiAcademicaOptionsValidator.Conferir(lidas)]
            : [];
        Value = _falhas.Count == 0 ? lidas : new ApiAcademicaOptions();
    }

    /// <summary>As opções aceitas; vazias, com a consulta desligada, quando alguma foi recusada.</summary>
    public ApiAcademicaOptions Value { get; }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_falhas.Count > 0)
        {
            LogConfiguracaoRecusada(_logger, string.Join(" ", _falhas));
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // A leitura das opções lançaria uma exceção com o valor recusado, e a aplicação não subiria. Sem o número mal
    // escrito, as demais opções ainda são lidas, e todas as falhas saem juntas.
    private static ApiAcademicaOptions LerSem(string[] foraDoFormato, IConfigurationSection secao) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(secao.AsEnumerable(makePathsRelative: true)
                .Where(par => par.Value is not null && !foraDoFormato.Contains(par.Key, StringComparer.OrdinalIgnoreCase)))
            .Build()
            .Get<ApiAcademicaOptions>() ?? new ApiAcademicaOptions();

    private static bool EhNumeroMalEscrito(string? valor) =>
        valor is not null && !int.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);

    private static string DescreverNumeroMalEscrito(string opcao) =>
        ApiAcademicaOptionsValidator.Falha(opcao, "precisa ser um número inteiro.");

    [LoggerMessage(Level = LogLevel.Error, Message = "A consulta do vínculo ativo na API acadêmica ficou desligada, porque a configuração não foi aceita. {Falhas}")]
    private static partial void LogConfiguracaoRecusada(ILogger logger, string falhas);
}
