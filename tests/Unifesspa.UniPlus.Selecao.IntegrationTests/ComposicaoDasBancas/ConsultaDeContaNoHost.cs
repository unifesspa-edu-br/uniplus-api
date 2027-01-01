namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O host real da API, com o banco de teste, o processo publicado com uma portaria e a permissão de designar concedida por perfil,
/// em que só o que fica fora da API é simulado: o provedor de identidade, o contador de consultas, o registro restrito de
/// acesso e o fluxo do corpo da requisição, que conta o que o servidor lê.
/// </summary>
internal sealed class ConsultaDeContaNoHost : IAsyncDisposable
{
    internal const string CpfFicticio = "52998224725";
    internal const string CorpoDoPedido = "{\"cpf\":\"" + CpfFicticio + "\"}";
    internal const int LimiteDoCorpoEmBytes = 1024;

    private const string TipoDaResposta = "application/vnd.uniplus.conta-para-portaria.v1+json";

    private readonly WebApplicationFactory<HostAssemblyMarker> _api;
    private readonly HttpClient _cliente;
    private readonly CenarioDeDesignacaoParaAutorizacao _cenario;
    private readonly Guid _portariaId;

    private ConsultaDeContaNoHost(CascadingApiFactory fabrica, CenarioDeDesignacaoParaAutorizacao cenario, Guid portariaId)
    {
        _api = fabrica.WithWebHostBuilder(construtor => construtor.ConfigureTestServices(SimularForaDaApi));
        _cliente = _api.CreateClient();
        _cenario = cenario;
        _portariaId = portariaId;
    }

    internal LimiteDeConsultasSimulado Limite { get; } = new();

    internal ContasPorCpfSimulado Contas { get; } = new()
    {
        Conta = new(TestAuthHandler.DefaultIssuer, "conta-procurada-ficticia", "Maria de Souza Ficticia", "maria.ficticia@unifesspa.edu.br"),
    };

    internal RegistroDaConsultaObservado Registro { get; } = new();

    internal ObservadorDoCorpoDaRequisicao Corpo { get; } = new();

    internal ColetorDeRegistros Registros { get; } = new();

    internal static async Task<ConsultaDeContaNoHost> CriarAsync(CascadingFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            cenario.Contexto, cenario.ProcessoId, "90/2026", cenario.Banca.BancaId);

        return new ConsultaDeContaNoHost(fixture.Factory, cenario, portaria.Id);
    }

    internal static ByteArrayContent Json(string texto)
    {
        ByteArrayContent conteudo = new(Encoding.UTF8.GetBytes(texto));
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        return conteudo;
    }

    /// <summary>Um corpo com o CPF e o preenchimento necessário para ter exatamente o tamanho pedido, declarado no cabeçalho.</summary>
    internal static ByteArrayContent JsonComTamanho(int bytes) => Json(JsonComPreenchimentoAte(bytes));

    /// <summary>O mesmo corpo, enviado sem o tamanho declarado.</summary>
    internal static ConteudoSemTamanhoDeclarado JsonSemTamanhoDeclarado(int bytes)
    {
        ConteudoSemTamanhoDeclarado conteudo = new(Encoding.UTF8.GetBytes(JsonComPreenchimentoAte(bytes)));
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        return conteudo;
    }

    private static string JsonComPreenchimentoAte(int bytes) =>
        JsonComPreenchimento(bytes - JsonComPreenchimento(0).Length);

    private static string JsonComPreenchimento(int tamanho) =>
        $"{{\"cpf\":\"{CpfFicticio}\",\"observacao\":\"{new string('x', tamanho)}\"}}";

    internal static async Task<string?> CodigoDoProblemaAsync(HttpResponseMessage resposta)
    {
        ArgumentNullException.ThrowIfNull(resposta);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());

        return problema.RootElement.GetProperty("code").GetString();
    }

    /// <summary>Concede a permissão de designar na unidade responsável pelas fases do processo à conta informada.</summary>
    internal async Task ConcederPermissaoDeDesignarAsync(string conta)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(_api.Services, PermissaoSelecao.BancasDesignar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(_api.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
    }

    /// <summary>Envia a consulta da portaria; sem conta, a requisição vai sem login.</summary>
    internal async Task<HttpResponseMessage> ConsultarAsync(string? conta, HttpContent corpo)
    {
        string endereco = $"/api/selecao/processos-seletivos/{_cenario.ProcessoId}/portarias/{_portariaId}/consulta-de-conta";
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(endereco, UriKind.Relative)) { Content = corpo };
        pedido.Headers.TryAddWithoutValidation("Accept", TipoDaResposta);
        pedido.Headers.TransferEncodingChunked = corpo is ConteudoSemTamanhoDeclarado;
        if (conta is not null)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        }

        return await _cliente.SendAsync(pedido);
    }

    private void SimularForaDaApi(IServiceCollection servicos)
    {
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILimiteDeConsultasDeConta>(Limite));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IContasPorCpf>(Contas));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(Registro));
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(Corpo));
        servicos.AcrescentarAoConjuntoDeRegistros(ServiceDescriptor.Singleton<IStartupFilter, FiltroDoCorpoObservado>());
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(Registros.CriarFactory()));
    }

    public async ValueTask DisposeAsync()
    {
        _cliente.Dispose();
        await _api.DisposeAsync();
        await _cenario.DisposeAsync();
    }

    private static MonolitoDbContext CriarContexto(string conexao)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(conexao).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;

        return new MonolitoDbContext(opcoes);
    }
}
