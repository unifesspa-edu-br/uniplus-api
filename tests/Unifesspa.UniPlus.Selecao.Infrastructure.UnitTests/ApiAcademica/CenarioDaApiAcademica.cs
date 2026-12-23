namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A consulta montada pelo registro real, com a rede e o relógio simulados e todos os registros coletados.</summary>
internal sealed class CenarioDaApiAcademica : IDisposable
{
    public const string Servidor = "academico.exemplo.test";
    public const string Segredo = "segredo-da-api-academica";

    /// <summary>Tempo real máximo de um teste preso; o comportamento usa só o relógio controlado.</summary>
    public static readonly TimeSpan LimiteDoTeste = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim _consultasRecebidas = new(0);
    private readonly ServiceProvider _servicos;

    public CenarioDaApiAcademica(
        Func<RequisicaoRecebida, CancellationToken, Task<HttpResponseMessage>> servico,
        Dictionary<string, string?>? opcoes = null,
        Action<IServiceCollection>? ajustar = null)
    {
        Rede = new RedeSimulada((recebida, cancelamento) => recebida.Endereco.Host == Servidor
            ? servico(recebida, cancelamento)
            : DoKeycloak(recebida));
        Rede.AoReceber = Anotar;
        _servicos = Montar(opcoes ?? OpcoesValidas(), ajustar);
    }

    public CenarioDaApiAcademica(Func<RequisicaoRecebida, HttpResponseMessage> servico, Dictionary<string, string?>? opcoes = null)
        : this((recebida, _) => Task.FromResult(servico(recebida)), opcoes)
    {
    }

    public RedeSimulada Rede { get; }

    public RelogioDeTeste Relogio { get; } = new();

    public ColetorDeRegistros Registros { get; } = new();

    public List<HttpRequestMessage> Requisicoes { get; } = [];

    public Func<RequisicaoRecebida, Task<HttpResponseMessage>> DoKeycloak { get; set; } = EntregarTokensNumerados();

    public IReadOnlyList<RequisicaoRecebida> Consultas => Rede.RecebidasEm(Servidor);

    public static Dictionary<string, string?> OpcoesValidas() => new()
    {
        ["ApiAcademica:BaseUrl"] = $"https://{Servidor}",
        ["ApiAcademica:OAuth:TokenEndpoint"] = RespostasSimuladas.EnderecoDoToken,
        ["ApiAcademica:OAuth:ClientId"] = "cliente-da-api-academica",
        ["ApiAcademica:OAuth:ClientSecret"] = Segredo,
        ["ApiAcademica:OAuth:Scope"] = "academico:leitura",
    };

    /// <summary>A resposta da API acadêmica quando nenhuma das pessoas tem vínculo.</summary>
    public static HttpResponseMessage NinguemComVinculo(int quantidade = 1) => RespostasSimuladas.Json(
        $$"""{"resultados":[{{string.Join(',', Enumerable.Range(0, quantidade).Select(posicao => $$"""{"posicao":{{posicao}},"possuiVinculoAtivoDeGraduacao":false}"""))}}]}""");

    public async Task<ResultadoDaConsultaDoVinculo> ConsultarAsync(IReadOnlyCollection<Cpf> cpfs, CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope escopo = _servicos.CreateAsyncScope();
        IConsultaDoVinculoAtivo consulta = escopo.ServiceProvider.GetRequiredService<IConsultaDoVinculoAtivo>();
        return await consulta.ConsultarAsync(cpfs, cancellationToken).WaitAsync(LimiteDoTeste, CancellationToken.None);
    }

    public Task<ResultadoDaConsultaDoVinculo> ConsultarUmaPessoaAsync(CancellationToken cancellationToken = default) =>
        ConsultarAsync([PersonasDeTeste.FernandaDrumond], cancellationToken);

    /// <summary>Aguarda a próxima consulta chegar à rede.</summary>
    public async Task AguardarConsultaAsync()
    {
        if (!await _consultasRecebidas.WaitAsync(LimiteDoTeste))
        {
            throw new TimeoutException("A consulta não chegou à rede.");
        }
    }

    public T Servico<T>()
        where T : notnull => _servicos.GetRequiredService<T>();

    public void Dispose()
    {
        _servicos.Dispose();
        Rede.Dispose();
        Registros.Dispose();
        _consultasRecebidas.Dispose();
    }

    private static Func<RequisicaoRecebida, Task<HttpResponseMessage>> EntregarTokensNumerados()
    {
        Func<RequisicaoRecebida, HttpResponseMessage> keycloak = RespostasSimuladas.TokensNumerados();
        return recebida => Task.FromResult(keycloak(recebida));
    }

    private void Anotar(HttpRequestMessage requisicao)
    {
        lock (Requisicoes)
        {
            Requisicoes.Add(requisicao);
        }

        if (requisicao.RequestUri!.Host == Servidor)
        {
            _consultasRecebidas.Release();
        }
    }

    private ServiceProvider Montar(Dictionary<string, string?> opcoes, Action<IServiceCollection>? ajustar)
    {
        ServiceCollection servicos = new();
        servicos.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(opcoes).Build());
        servicos.AddLogging(construtor => construtor.SetMinimumLevel(LogLevel.Trace).AddProvider(Registros));
        servicos.AddSingleton<TimeProvider>(Relogio);
        servicos.AddApiAcademicaClient();
        ajustar?.Invoke(servicos);
        servicos.ConfigureAll<HttpClientFactoryOptions>(http =>
            http.HttpMessageHandlerBuilderActions.Add(construtor => construtor.PrimaryHandler = Rede));

        return servicos.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}
