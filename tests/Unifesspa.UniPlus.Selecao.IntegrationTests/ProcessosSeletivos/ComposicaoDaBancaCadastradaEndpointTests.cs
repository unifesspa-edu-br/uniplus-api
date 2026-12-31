namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As rotas de composição, que já serviam às bancas do edital, usadas na banca que a unidade cadastrou na etapa e na fase.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ComposicaoDaBancaCadastradaEndpointTests(CascadingFixture fixture)
{
    [Theory(DisplayName = "A inclusão em banca paralela sem horários recusa titular e aceita suplente")]
    [InlineData("TITULAR", HttpStatusCode.UnprocessableEntity)]
    [InlineData("SUPLENTE", HttpStatusCode.Created)]
    public async Task Incluir_PessoaEmBancaParalelaSemHorarios_ConfereTitularidade(string titularidade, HttpStatusCode esperado)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, 3650);
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        VinculosDaBanca origem = await cenario.BancaDaEtapaAsync();
        string baseDasBancas = $"{RotaDaFase(cenario)}/etapas/{origem.EtapaId}/bancas";
        Guid primeira = await CadastrarAsync(cliente, conta, $"{baseDasBancas}/{origem.BancaId}");
        Guid segunda = await CadastrarAsync(cliente, conta, $"{baseDasBancas}/{origem.BancaId}", "Banca B");
        PessoaDaBanca pessoa = new("emissor", Guid.NewGuid().ToString());
        await cenario.DesignarAsync(VinculosDaBanca.From(origem.FaseId, primeira, origem.EtapaId).Value!, pessoa, FuncaoNaBanca.Presidencia);
        Guid pessoaId = (await cenario.IncluirNaPortariaAsync(pessoa, segunda)).Id;
        JsonElement resposta = await EnviarAsync(cliente, HttpMethod.Post, $"{baseDasBancas}/{segunda}/designacoes", conta,
            new { pessoaDaPortariaId = pessoaId, titularidade, funcao = "INTEGRANTE", vigenteDe = DateTimeOffset.UtcNow.AddMinutes(-1) }, esperado);
        if (titularidade == "TITULAR") ConferirRecusaDaBancaParalela(resposta);
    }

    private static void ConferirRecusaDaBancaParalela(JsonElement resposta)
    {
        JsonElement erro = resposta.GetProperty("errors").EnumerateArray().Single();
        erro.GetProperty("code").GetString().Should().Be("uniplus.selecao.banca.titular_em_banca_paralela");
        erro.GetProperty("field").GetString().Should().Be("pessoaDaPortariaId");
        erro.GetProperty("message").GetString().Should().Contain("Banca A");
    }

    [Fact(DisplayName = "Na etapa, a banca cadastrada recebe integrante, é confirmada pela portaria e tem a designação revogada")]
    public async Task NaEtapa_IncluiConfirmaERevoga()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, 3650);
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        VinculosDaBanca origem = await cenario.BancaDaEtapaAsync();
        string daEtapa = $"{RotaDaFase(cenario)}/etapas/{origem.EtapaId}/bancas";
        string rota = $"{daEtapa}/{await CadastrarAsync(cliente, conta, $"{daEtapa}/{origem.BancaId}")}";

        string designacao = (await EnviarAsync(cliente, HttpMethod.Post, $"{rota}/designacoes", conta, await PresidenciaAsync(cenario), HttpStatusCode.Created)).GetString()!;
        (await EstadosAsync(cliente, conta, rota)).Should().Equal("EM_MONTAGEM");
        await EnviarAsync(cliente, HttpMethod.Post, $"{rota}/designacoes/confirmacao", conta, null, HttpStatusCode.NoContent);
        (await EstadosAsync(cliente, conta, rota)).Should().Equal("DESIGNADA");
        await EnviarAsync(cliente, HttpMethod.Post, $"{rota}/designacoes/{designacao}/revogacao", conta, null, HttpStatusCode.NoContent);

        (await EstadosAsync(cliente, conta, rota)).Should().Equal("REVOGADA");
    }

    [Fact(DisplayName = "Na etapa, a banca cadastrada só é achada com a etapa dela")]
    public async Task NaEtapa_SemAEtapa_NaoEncontrada()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, 3650);
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        VinculosDaBanca origem = await cenario.BancaDaEtapaAsync();
        Guid nova = await CadastrarAsync(cliente, conta, $"{RotaDaFase(cenario)}/etapas/{origem.EtapaId}/bancas/{origem.BancaId}");

        await EnviarAsync(cliente, HttpMethod.Get, $"{RotaDaFase(cenario)}/bancas/{nova}/composicao", conta, null, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Na fase, a banca cadastrada recebe integrante e o deixa sair antes da confirmação")]
    public async Task NaFase_IncluiERetira()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, 3650);
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        string rota = $"{RotaDaFase(cenario)}/bancas/{await CadastrarAsync(cliente, conta, $"{RotaDaFase(cenario)}/bancas/{cenario.Banca.BancaId}")}";

        string designacao = (await EnviarAsync(cliente, HttpMethod.Post, $"{rota}/designacoes", conta, await PresidenciaAsync(cenario), HttpStatusCode.Created)).GetString()!;
        (await EstadosAsync(cliente, conta, rota)).Should().Equal("EM_MONTAGEM");
        await EnviarAsync(cliente, HttpMethod.Delete, $"{rota}/designacoes/{designacao}", conta, null, HttpStatusCode.NoContent);

        (await EstadosAsync(cliente, conta, rota)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Os parâmetros da entrevista da análise da etapa se definem e mudam pela revisão recebida")]
    public async Task NaEtapa_DefineADuracao()
    {
        SessaoDaBanca? sessao = SessaoDaBanca.Criar("PRESENCIAL", "Sala 1", null, "banca").Value;
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            CriarContexto, 3650, declararNaBancaDaEtapa: banca => banca.DeclararSessaoELiberacao(sessao, null));
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        VinculosDaBanca banca = await cenario.BancaDaEtapaAsync();
        string rota = $"{RotaDaFase(cenario)}/etapas/{banca.EtapaId}/bancas/{banca.BancaId}/parametros-da-entrevista";

        await EnviarAsync(cliente, HttpMethod.Put, rota, conta, new { duracaoEmMinutos = 20 }, HttpStatusCode.NoContent, "\"0\"");
        await EnviarAsync(cliente, HttpMethod.Put, rota, conta, new { duracaoEmMinutos = 30 }, HttpStatusCode.PreconditionFailed, "\"0\"");
        await EnviarAsync(cliente, HttpMethod.Put, rota, conta, new { duracaoEmMinutos = 30 }, HttpStatusCode.NoContent, "\"1\"");

        (await cenario.Contexto.Set<DefinicaoDosParametrosDaEntrevista>().AsNoTracking().Where(definicao => definicao.BancaId == banca.BancaId)
            .OrderBy(static definicao => definicao.Numero).Select(static definicao => definicao.DuracaoEmMinutos).ToArrayAsync()).Should().Equal(20, 30);
    }

    private static string RotaDaFase(CenarioDeDesignacaoParaAutorizacao cenario) =>
        $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.Banca.FaseId}";

    private static async Task<object> PresidenciaAsync(CenarioDeDesignacaoParaAutorizacao cenario) => new
    {
        pessoaDaPortariaId = (await cenario.IncluirNaPortariaAsync(new("emissor", Guid.NewGuid().ToString(), "Pessoa de Teste"))).Id,
        titularidade = "TITULAR",
        funcao = "PRESIDENCIA",
        vigenteDe = DateTimeOffset.UtcNow.AddMinutes(-1),
    };

    private static async Task<Guid> CadastrarAsync(HttpClient cliente, string conta, string rotaDaPrimeira, string nome = "Banca A") =>
        (await EnviarAsync(cliente, HttpMethod.Post, $"{rotaDaPrimeira}/bancas-cadastradas", conta, new { nome }, HttpStatusCode.Created))
            .GetProperty("bancaId").GetGuid();

    private static async Task<string?[]> EstadosAsync(HttpClient cliente, string conta, string rota) =>
        [.. (await EnviarAsync(cliente, HttpMethod.Get, $"{rota}/composicao", conta, null, HttpStatusCode.OK)).GetProperty("designacoes")
            .EnumerateArray().Select(static designacao => designacao.GetProperty("estado").GetProperty("codigo").GetString())];

    private static async Task<JsonElement> EnviarAsync(
        HttpClient cliente, HttpMethod metodo, string rota, string conta, object? corpo, HttpStatusCode esperado, string? ifMatch = null)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        if (metodo == HttpMethod.Post) pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (ifMatch is not null) pedido.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(esperado, texto);
        return texto.Length == 0 ? default : JsonSerializer.Deserialize<JsonElement>(texto);
    }

    private async Task<string> ConcederAsync()
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(
            fixture.Factory.Services, PermissaoSelecao.BancasDesignar.Codigo, PermissaoSelecao.BancasConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return conta;
    }

    private UniPlusDbContext CriarContexto() => new MonolitoDbContext(new DbContextOptionsBuilder<MonolitoDbContext>()
        .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
        .AddInterceptors(
            new SoftDeleteInterceptor(TimeProvider.System, userContext: null), new AuditableInterceptor(TimeProvider.System, userContext: null)).Options);
}
