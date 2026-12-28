namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Os integrantes da banca do cenário, com a permissão e a designação que cada teste pede, e os pedidos deles à rota do parecer.</summary>
internal sealed class BancaDoParecerPeloEndpoint(
    CascadingFixture fixture, CenarioDoParecerSobreOCalculo cenario, WebApplicationFactory<HostAssemblyMarker> api) : IAsyncDisposable
{
    internal CenarioDoParecerSobreOCalculo Cenario => cenario;

    internal int LeiturasDoCodec => api.Services.GetRequiredService<HostDaConsultaDosPareceresDeTeste.ContagemDeLeituras>().Quantidade;

    internal static async Task<BancaDoParecerPeloEndpoint> CriarAsync(CascadingFixture fixture, DateTimeOffset? inicioDaFase = null) =>
        new(fixture, await CenarioDoParecerSobreOCalculo.CriarAsync(() => CriarContexto(fixture), inicioDaFase), fixture.Factory);

    /// <summary>A banca na API que lê o processo publicado como um processo pelo ENEM, o que a consulta das inscrições precisa.</summary>
    internal static async Task<BancaDoParecerPeloEndpoint> CriarParaConsultaAsync(CascadingFixture fixture) =>
        new(fixture, await CenarioDoParecerSobreOCalculo.CriarAsync(() => CriarContexto(fixture)), HostDaConsultaDosPareceresDeTeste.Criar(fixture));

    private static MonolitoDbContext CriarContexto(CascadingFixture fixture) => new(new DbContextOptionsBuilder<MonolitoDbContext>()
        .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
        .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
            new AuditableInterceptor(TimeProvider.System, userContext: null)).Options);

    internal async Task<string> IntegranteAsync(FuncaoNaBanca funcao = FuncaoNaBanca.Integrante)
    {
        string conta = await ComPermissaoAsync();
        await DesignarAsync(conta, funcao);
        return conta;
    }

    /// <summary>Uma conta com a permissão na unidade da fase, sem designação em banca nenhuma.</summary>
    internal async Task<string> ComPermissaoAsync(Guid? unidadeId = null)
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.InscricoesEmitirParecerDeClassificacao.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(unidadeId ?? UnidadesDeTeste.Ceps.OrigemId));
        return conta;
    }

    internal async Task<DesignacaoNaBanca> DesignarAsync(string conta, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante)
    {
        DateTimeOffset inicio = CenarioDeDesignacaoParaAutorizacao.Inicio;
        PessoaDaBanca pessoa = new(TestAuthHandler.DefaultIssuer, conta);
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            cenario.Contexto, cenario.ProcessoId, Guid.NewGuid().ToString("N")[..8], cenario.BancaId);
        await PortariasNoBancoDeTeste.IncluirAsync(cenario.Contexto, portaria.Id, pessoa);
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(cenario.BancaId, pessoa, TitularidadeNaBanca.Titular, funcao, inicio, inicio.AddDays(3650));
        designacao.Designar(portaria.Id, cenario.VersaoId, pessoa, inicio.AddDays(-1));
        cenario.Contexto.Add(designacao);
        await cenario.Contexto.SaveChangesAsync();
        return designacao;
    }

    internal Task<HttpResponseMessage> FavoravelAsync(string? conta, CalculoDaClassificacao calculo, params Guid[] inscricoes) =>
        PostarAsync(conta, new { calculoId = calculo.Id, motivoId = cenario.MotivoFavoravel, inscricaoIds = inscricoes });

    internal Task<HttpResponseMessage> DesfavoravelAsync(string? conta, CalculoDaClassificacao calculo, string? texto, params Guid[] inscricoes) =>
        PostarAsync(conta, new
        {
            calculoId = calculo.Id,
            motivoId = cenario.MotivoDesfavoravel,
            inscricaoIds = inscricoes,
            itensDescumpridos = new[] { "3.8" },
            textoComplementar = texto,
        });

    internal Task<HttpResponseMessage> PostarAsync(string? conta, object corpo, string? chave = null) =>
        EnviarAsync(conta, JsonSerializer.Serialize(corpo), chave ?? Guid.NewGuid().ToString());

    internal Task<HttpResponseMessage> EnviarAsync(
        string? conta, string corpo, string? chave, Guid? faseId = null, Guid? bancaId = null, HttpClient? servidor = null) =>
        RequisitarAsync(HttpMethod.Post, Rota("pareceres-da-classificacao", faseId, bancaId), conta, (corpo, chave), servidor);

    /// <summary>A rota de um recurso da banca do cenário, ou de outra fase ou banca do mesmo processo.</summary>
    internal Uri Rota(string recurso, Guid? faseId = null, Guid? bancaId = null) => new(
        $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{faseId ?? cenario.FaseId}/bancas/{bancaId ?? cenario.BancaId}/{recurso}",
        UriKind.Relative);

    /// <param name="envio">O corpo e a chave de idempotência; nulo para quem só consulta.</param>
    internal async Task<HttpResponseMessage> RequisitarAsync(
        HttpMethod metodo, Uri rota, string? conta, (string Corpo, string? Chave)? envio = null, HttpClient? servidor = null)
    {
        using HttpClient cliente = api.CreateClient();
        using HttpRequestMessage pedido = new(metodo, rota);
        if (envio is { } enviado)
            pedido.Content = new StringContent(enviado.Corpo, Encoding.UTF8, "application/json");
        if (envio?.Chave is { } chave)
            pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave);
        if (conta is not null)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        }
        return await (servidor ?? cliente).SendAsync(pedido);
    }

    /// <summary>Consulta a rota do parecer; o complemento é o que vem depois dela, como «/situacao» ou «?calculoId=…».</summary>
    internal async Task<HttpResponseMessage> ConsultarAsync(string conta, string complemento)
    {
        using HttpClient cliente = api.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(
            $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.FaseId}/bancas/{cenario.BancaId}/pareceres-da-classificacao{complemento}",
            UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    /// <summary>As inscrições a que o acesso da conta ficou registrado neste processo, na ordem dos registros.</summary>
    internal IReadOnlyList<RegistroDecisaoAcesso> AcessosAsInscricoes(string conta) =>
        [.. api.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.AtorContaId == conta && registro.ProcessoId == cenario.ProcessoId && registro.InscricaoId is not null)];

    public async ValueTask DisposeAsync()
    {
        // A API da fixture é de todos os testes; só a criada para esta banca é descartada.
        if (!ReferenceEquals(api, fixture.Factory)) await api.DisposeAsync();
        await cenario.DisposeAsync();
    }
}
