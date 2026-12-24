namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A listagem de inscrições só é entregue depois da decisão permitida e do registro gravado (ADR-0153).</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ListagemDeInscricoesSoDepoisDoRegistroEndpointTests : IAsyncLifetime
{
    private const string Midia = "application/vnd.uniplus.inscricao-do-processo.v1+json";

    private readonly CascadingFixture _fixture;
    private readonly ConcessoesDasPersonas _concessoes;
    private readonly SemeadorDoCenarioDeAcesso _cenarios;

    public ListagemDeInscricoesSoDepoisDoRegistroEndpointTests(CascadingFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        _fixture = fixture;
        _concessoes = new ConcessoesDasPersonas(fixture);
        _cenarios = new SemeadorDoCenarioDeAcesso(fixture);
    }

    public Task InitializeAsync() => _concessoes.RemoverDeTodasAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "Sem o registro de cada inscrição gravado a página não é entregue")]
    public async Task RegistroNaoGravado_NaoEntregaAPagina()
    {
        CenarioDeAcessoAosDados cenario = await SemearComPermissaoAsync(nameof(RegistroNaoGravado_NaoEntregaAPagina));
        string[] numeros = await NumerosDasInscricoesAsync(cenario);
        using LogsCapturados logs = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(logs, static services => services.RecusarRegistroDeInscricao());

        using HttpResponseMessage resposta = await ListarAsync(host, cenario.RotaDaLista());

        await ExigirRespostaSemInscricaoAsync(resposta, HttpStatusCode.ServiceUnavailable, cenario, numeros, logs);
    }

    [Fact(DisplayName = "Permissão retirada antes da leitura responde como processo não encontrado e registra a negativa")]
    public async Task DecisaoNegada_RecusaERegistra()
    {
        CenarioDeAcessoAosDados cenario = await SemearComPermissaoAsync(nameof(DecisaoNegada_RecusaERegistra));
        string[] numeros = await NumerosDasInscricoesAsync(cenario);
        LeiturasDasConcessoes? leituras = null;
        using LogsCapturados logs = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(logs, services =>
            leituras = services.RetirarConcessoesDepoisDaPrimeiraLeitura());

        using HttpResponseMessage resposta = await ListarAsync(host, cenario.RotaDaLista());

        await ExigirRespostaSemInscricaoAsync(resposta, HttpStatusCode.NotFound, cenario, numeros, logs);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        leituras!.Total.Should().BeGreaterThan(1, "o filtro da rota permitiu, e a recusa é da decisão que a consulta exerce");
        ExigirNegativaDaConsulta(host, cenario);
    }

    private async Task<CenarioDeAcessoAosDados> SemearComPermissaoAsync(string nome)
    {
        CenarioDeAcessoAosDados cenario = await _cenarios.SemearAsync(nome);
        await _concessoes.ConcederAsync(PersonasDoAcesso.Diogo, cenario.Processo.UnidadeId,
            PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar,
            PermissaoSelecao.DadosInternosConsultar);
        return cenario;
    }

    private WebApplicationFactory<HostAssemblyMarker> ComServicos(LogsCapturados logs, Action<IServiceCollection> trocar) =>
        _fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)));
            trocar(services);
        }));

    private static async Task<HttpResponseMessage> ListarAsync(WebApplicationFactory<HostAssemblyMarker> host, string rota)
    {
        using HttpClient cliente = host.CreateClient();
        return await RequisicoesAutenticadas.GetAsync(cliente, PersonasDoAcesso.Diogo, rota, Midia);
    }

    private async Task<string[]> NumerosDasInscricoesAsync(CenarioDeAcessoAosDados cenario)
    {
        using HttpResponseMessage resposta = await ListarAsync(_fixture.Factory, cenario.RotaDaLista());
        using JsonDocument pagina = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        string[] numeros = [.. pagina.RootElement.EnumerateArray().Select(static item => item.GetProperty("numeroInscricao").GetString()!)];
        numeros.Should().NotBeEmpty();
        return numeros;
    }

    private static async Task ExigirRespostaSemInscricaoAsync(HttpResponseMessage resposta, HttpStatusCode esperado,
        CenarioDeAcessoAosDados cenario, string[] numeros, LogsCapturados logs)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(esperado, corpo);
        string[] daPessoa =
        [
            PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.FernandaDrumond.Valor,
            PersonasDeTeste.FernandaDrumond.Mascarado, .. numeros,
        ];
        ExigirAusencia([corpo], [cenario.InscricaoId.ToString(), .. daPessoa]);
        ExigirAusencia(logs.Mensagens, daPessoa);
    }

    private static void ExigirAusencia(IReadOnlyCollection<string> textos, string[] dados) =>
        textos.Should().NotBeEmpty().And.OnlyContain(texto => !dados.Any(dado => texto.Contains(dado, StringComparison.Ordinal)));

    private static void ExigirNegativaDaConsulta(WebApplicationFactory<HostAssemblyMarker> host, CenarioDeAcessoAosDados cenario) =>
        host.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.ProcessoId == cenario.Processo.Id && !registro.Permitido)
            .Should().ContainSingle().Which.Permissao.Should().Be(PermissaoSelecao.InscricoesConsultar.Codigo);
}
