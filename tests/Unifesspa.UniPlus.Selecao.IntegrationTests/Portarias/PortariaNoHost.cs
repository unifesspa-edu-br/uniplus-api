namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// O host real da API para as rotas das portarias, em que só o que fica fora dela é simulado: o provedor de identidade, o
/// contador de consultas, o registro restrito de acesso e o armazenamento dos termos.
/// </summary>
internal sealed class PortariaNoHost : IAsyncDisposable
{
    internal const string EmailInstitucionalDaConta = "maria.ficticia@unifesspa.edu.br";

    private readonly CascadingFixture _fixture;
    private readonly WebApplicationFactory<HostAssemblyMarker> _api;
    private readonly HttpClient _cliente;

    internal PortariaNoHost(CascadingFixture fixture)
        : this(fixture, static _ => { })
    {
    }

    internal PortariaNoHost(CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> api)
    {
        _fixture = fixture;
        _api = api;
        _cliente = _api.CreateClient();
    }

    internal PortariaNoHost(CascadingFixture fixture, Action<IServiceCollection> configurar)
    {
        _fixture = fixture;
        _api = fixture.Factory.WithWebHostBuilder(construtor => construtor.ConfigureTestServices(servicos =>
        {
            SimularForaDaApi(servicos);
            configurar(servicos);
        }));
        _cliente = _api.CreateClient();
    }

    internal ContasPorCpfSimulado Contas { get; } = new() { Conta = ContaCom(EmailInstitucionalDaConta) };

    internal LimiteDeConsultasSimulado Limite { get; } = new();

    internal ColetorDeRegistros Registros { get; } = new();

    internal static ContaEncontrada ContaCom(string email) =>
        new(TestAuthHandler.DefaultIssuer, "conta-procurada-ficticia", "Maria de Souza Ficticia", email);

    internal Task<string> ContaNaUnidadeAsync(Guid unidade) => PedidosDaComposicao.NovaContaNaUnidadeAsync(_api.Services, unidade);

    internal async Task<HttpResponseMessage> EnviarAsync(
        HttpMethod metodo, Guid processoId, string caminho, string conta, object? corpo = null, string? chaveDeIdempotencia = null)
    {
        string endereco = $"/api/selecao/processos-seletivos/{processoId}/{caminho}";
        using HttpRequestMessage pedido = new(metodo, new Uri(endereco, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chaveDeIdempotencia ?? Guid.NewGuid().ToString());
        pedido.Content = corpo is null ? null : JsonContent.Create(corpo);

        return await _cliente.SendAsync(pedido);
    }

    /// <summary>Envia o pedido, exige o sucesso e devolve o corpo da resposta.</summary>
    internal async Task<string> ExigirAsync(HttpMethod metodo, Guid processoId, string caminho, string conta, object? corpo = null)
    {
        using HttpResponseMessage resposta = await EnviarAsync(metodo, processoId, caminho, conta, corpo);
        string lido = await resposta.Content.ReadAsStringAsync();
        resposta.IsSuccessStatusCode.Should().BeTrue("{0} {1} respondeu {2}: {3}", metodo, caminho, resposta.StatusCode, lido);

        return lido;
    }

    internal static Guid Identificador(string corpo, string propriedade = "id")
    {
        using JsonDocument documento = JsonDocument.Parse(corpo);

        return documento.RootElement.GetProperty(propriedade).GetGuid();
    }

    /// <summary>Abre o envio de um termo na portaria e devolve a referência que a inclusão repete.</summary>
    internal async Task<(Guid Id, string ETag)> AbrirTermoAsync(Guid processoId, Guid portariaId, string conta)
    {
        string corpo = await ExigirAsync(
            HttpMethod.Post, processoId, $"portarias/{portariaId}/termos", conta, new { tamanhoBytes = 100 });

        return (Identificador(corpo, "termoId"), "etiqueta");
    }

    internal static object PedidoDeInclusao(
        (Guid Id, string ETag)? termo, string telefone = "(94) 99999-0000", string email = "maria@exemplo.test") => new
        {
            cpf = ConsultaDeContaNoHost.CpfFicticio,
            telefone,
            email,
            termo = termo is { } enviado ? new { id = enviado.Id, etag = enviado.ETag } : null,
        };

    /// <summary>O resultado do verificador para o termo, aplicado como o consumidor da fila o aplica.</summary>
    internal async Task VerificarTermoAsync(Guid termoId)
    {
        await using UniPlusDbContext contexto = ProcessoComUnidadeDasBancas.CriarContexto(_fixture.ConnectionString);
        TermoAssinadoDaBanca termo = await contexto.Set<TermoAssinadoDaBanca>().AsNoTracking().SingleAsync(t => t.Id == termoId);
        ResultadoDaVerificacaoDeArquivo resultado = new(termoId, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica,
            new string('a', 64), 100, FormatosDoContratoDoVerificador.ParaContrato(((IArquivoEnviado)termo).FormatoDoConteudo));
        await RegistrarResultadoDaVerificacaoDoTermoHandler.Handle(
            resultado, new TermoAssinadoDaBancaRepository(contexto), contexto, TimeProvider.System, NullLogger.Instance, default);
    }

    private void SimularForaDaApi(IServiceCollection servicos)
    {
        IArmazenamentoDosTermosDaBanca armazenamento = Substitute.For<IArmazenamentoDosTermosDaBanca>();
        armazenamento.Disponivel.Returns(true);
        armazenamento.GerarUrlDeEnvioAsync(default!, default!, default, default).ReturnsForAnyArgs("https://armazenamento.test/envio");
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(armazenamento));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILimiteDeConsultasDeConta>(Limite));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IContasPorCpf>(Contas));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(new RegistroDaConsultaObservado()));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(Registros.CriarFactory()));
    }

    public async ValueTask DisposeAsync()
    {
        _cliente.Dispose();
        await _api.DisposeAsync();
    }
}
