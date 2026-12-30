namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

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
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A banca com cadastros e uma pessoa que tenta assumi-los ou atribuí-los pela API, com a permissão e a designação que o teste lhe dá.</summary>
internal sealed class AssuncaoPelaRotaDeTeste(CascadingFixture fixture, CenarioDeCadastrosDaBanca cenario, string? conta = null)
    : IAsyncDisposable
{
    internal string Conta { get; } = conta ?? $"avaliadora.ficticia.{Guid.NewGuid():N}";
    internal CenarioDeCadastrosDaBanca Cenario => cenario;

    internal static async Task<AssuncaoPelaRotaDeTeste> CriarAsync(
        CascadingFixture fixture, int? limite = null, string? forma = "ESCOLHA_DO_AVALIADOR", bool comPreAnalise = false) =>
        new(fixture, await CenarioDeCadastrosDaBanca.CriarAsync(() => CriarContexto(fixture), limite, forma, comPreAnalise));

    /// <summary>A pessoa que tenta agir na banca de pré-análise do processo.</summary>
    internal static async Task<AssuncaoPelaRotaDeTeste> CriarNaPreAnaliseAsync(CascadingFixture fixture) =>
        new(fixture, await CenarioDeCadastrosDaBanca.CriarNaPreAnaliseAsync(() => CriarContexto(fixture)));

    /// <summary>A pessoa que tenta agir na banca de pré-análise de um processo que outro apoio já publicou.</summary>
    internal static async Task<AssuncaoPelaRotaDeTeste> SobrePublicadoAsync(CascadingFixture fixture, Guid processoId) =>
        new(fixture, await CenarioDeCadastrosDaBanca.NaPreAnaliseDoPublicadoAsync(CriarContexto(fixture), processoId));

    /// <summary>A pessoa designada à banca da etapa e com a permissão de avaliar na unidade da fase.</summary>
    internal async Task<DesignacaoNaBanca> HabilitarPessoaAsync()
    {
        await ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar.Codigo);
        return await DesignarAsync();
    }

    internal Task<DesignacaoNaBanca> DesignarAsync(FuncaoNaBanca funcao = FuncaoNaBanca.Integrante) =>
        cenario.DesignarAsync(new PessoaDaBanca(TestAuthHandler.DefaultIssuer, Conta), funcao);

    internal Task ConcederConsultaAsync() => ConcederAsync(PermissaoSelecao.AvaliacoesConsultar.Codigo);

    internal Task ConcederAsync(params string[] permissoes) =>
        ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, Conta, UnidadesDeTeste.Ceps.OrigemId, permissoes);

    /// <summary>A permissão de avaliar em outra unidade, quando a fase da banca não é a do cenário.</summary>
    internal Task ConcederAvaliacaoNaUnidadeAsync(Guid unidadeId) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, Conta, unidadeId, PermissaoSelecao.AvaliacoesAvaliar.Codigo);

    /// <summary>A permissão de consultar em outra unidade, quando a fase da banca não é a do cenário.</summary>
    internal Task ConcederConsultaNaUnidadeAsync(Guid unidadeId) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, Conta, unidadeId, PermissaoSelecao.AvaliacoesConsultar.Codigo);

    internal string Rota(Guid cadastro) =>
        Rota(cenario.ProcessoId, cenario.Banca.FaseId, cenario.Banca.EtapaId!.Value, cenario.Banca.BancaId, cadastro);

    internal static string Rota(Guid processo, Guid fase, Guid etapa, Guid banca, Guid cadastro) =>
        $"/api/selecao/processos-seletivos/{processo}/fases/{fase}/etapas/{etapa}/bancas/{banca}/avaliacoes/{cadastro}/assuncao";

    internal Task<HttpResponseMessage> AssumirAsync(string rota, string? chave = null, bool autenticada = true, bool comChave = true,
        WebApplicationFactory<HostAssemblyMarker>? host = null) =>
        EnviarAsync(rota, corpo: null, chave, autenticada, comChave, host);

    internal async Task<HttpResponseMessage> EnviarAsync(string rota, object? corpo, string? chave = null, bool autenticada = true, bool comChave = true,
        WebApplicationFactory<HostAssemblyMarker>? host = null)
    {
        using HttpClient cliente = (host ?? fixture.Factory).CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative));
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        if (comChave) pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        if (autenticada)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
        }
        return await cliente.SendAsync(pedido);
    }

    internal static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }

    public ValueTask DisposeAsync() => cenario.DisposeAsync();

    internal static MonolitoDbContext CriarContexto(MonolitoPostgresFixtureBase<CascadingApiFactory> fixture) => new(new DbContextOptionsBuilder<MonolitoDbContext>()
        .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
        .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
            new AuditableInterceptor(TimeProvider.System, userContext: null)).Options);
}
