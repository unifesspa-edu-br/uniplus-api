namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

/// <summary>Cria ofertas e envia os pedidos das turmas de ingresso, como administrador (sem identificação de conta) ou como uma pessoa.</summary>
internal sealed class ApoioDosEndpointsDeTurmaDeIngresso
{
    internal const string Curriculo = "2876732";

    private readonly ConfiguracaoEndpointFixture _fixture;
    private readonly ApoioDosEndpointsDeOfertaCurso _ofertas;

    internal ApoioDosEndpointsDeTurmaDeIngresso(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
        _ofertas = new ApoioDosEndpointsDeOfertaCurso(fixture);
    }

    internal ConfiguracaoEndpointFixture Fixture => _fixture;

    /// <summary>Uma oferta nova, com as vagas anuais dadas (nulo, sem limite), criada pelo endpoint.</summary>
    internal async Task<Guid> CriarOfertaAsync(int? vagasAnuais = 30, params (string Campo, object? Valor)[] ajustes)
    {
        ApoioDosEndpointsDeOfertaCurso.DependenciasDaOferta dependencias = await _ofertas.SemearDependenciasAsync("turmas");
        Dictionary<string, object?> corpo = ApoioDosEndpointsDeOfertaCurso.CorpoOferta(dependencias);
        corpo["vagasAnuaisAutorizadas"] = vagasAnuais;
        foreach ((string campo, object? valor) in ajustes)
        {
            corpo[campo] = valor;
        }

        using HttpClient client = _fixture.Factory.CreateClient();
        return await ApoioDosEndpointsDeOfertaCurso.CriarOfertaAsync(client, corpo);
    }

    internal static Dictionary<string, object?> Corpo(
        int? numero = 1, string? nome = "Entrada do 1º semestre", int? ano = 2027, int? periodo = 2, int? vagas = 15, string? curriculo = Curriculo) =>
        new()
        {
            ["numero"] = numero,
            ["nome"] = nome,
            ["anoDeIngresso"] = ano,
            ["periodoDeIngresso"] = periodo,
            ["totalDeVagas"] = vagas,
            ["identificadorDoCurriculoNoSistemaAcademico"] = curriculo,
        };

    internal static string Rota(Guid ofertaId, Guid? turmaId = null, bool admin = true) =>
        $"/api/configuracao/{(admin ? "admin/" : string.Empty)}ofertas-curso/{ofertaId}/turmas{(turmaId is { } id ? $"/{id}" : string.Empty)}";

    internal Task<HttpResponseMessage> CadastrarAsync(Guid ofertaId, object corpo, string? contaId = null) =>
        EnviarAsync(HttpMethod.Post, Rota(ofertaId), corpo, contaId, comChave: true);

    internal Task<HttpResponseMessage> AlterarAsync(Guid ofertaId, Guid turmaId, object corpo, string? contaId = null) =>
        EnviarAsync(HttpMethod.Put, Rota(ofertaId, turmaId), corpo, contaId, comChave: true);

    internal Task<HttpResponseMessage> ExcluirAsync(Guid ofertaId, Guid turmaId, string? contaId = null) =>
        EnviarAsync(HttpMethod.Delete, Rota(ofertaId, turmaId), null, contaId, comChave: false);

    internal Task<HttpResponseMessage> ListarAsync(Guid ofertaId) =>
        EnviarAsync(HttpMethod.Get, Rota(ofertaId, admin: false), null, null, comChave: false, semLogin: true);

    internal Task<HttpResponseMessage> ObterAsync(Guid ofertaId, Guid turmaId) =>
        EnviarAsync(HttpMethod.Get, Rota(ofertaId, turmaId, admin: false), null, null, comChave: false, semLogin: true);

    /// <summary>Um pedido sem nenhuma credencial, para provar que a recusa de acesso vem antes de qualquer leitura.</summary>
    internal Task<HttpResponseMessage> EnviarSemLoginAsync(HttpMethod metodo, string rota, object? corpo) =>
        EnviarAsync(metodo, rota, corpo, null, comChave: metodo != HttpMethod.Delete, semLogin: true);

    /// <summary>Cadastra e devolve o identificador da turma, conferindo o 201.</summary>
    internal async Task<Guid> CadastrarComSucessoAsync(Guid ofertaId, object corpo)
    {
        using HttpResponseMessage resposta = await CadastrarAsync(ofertaId, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return await resposta.Content.ReadFromJsonAsync<Guid>();
    }

    /// <summary>O status, o código da raiz e os pares (campo, código) de <c>errors[]</c>, na ordem da resposta.</summary>
    internal static async Task<(int Status, string? Codigo, (string? Campo, string Codigo)[] Erros)> LerRecusaAsync(HttpResponseMessage resposta)
    {
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement raiz = problema.RootElement;
        (string? Campo, string Codigo)[] erros = raiz.TryGetProperty("errors", out JsonElement lista)
            ? [.. lista.EnumerateArray().Select(static e => (
                e.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null,
                e.GetProperty("code").GetString()!))]
            : [];

        return ((int)resposta.StatusCode, raiz.TryGetProperty("code", out JsonElement codigo) ? codigo.GetString() : null, erros);
    }

    internal static string Codigo(string motivo) => $"uniplus.configuracao.turma_de_ingresso.{motivo}";

    internal async Task<JsonElement[]> TurmasDaListaAsync(Guid ofertaId)
    {
        using HttpResponseMessage resposta = await ListarAsync(ofertaId);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument lista = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());

        return [.. lista.RootElement.EnumerateArray().Select(static e => e.Clone())];
    }

    private async Task<HttpResponseMessage> EnviarAsync(
        HttpMethod metodo, string rota, object? corpo, string? contaId, bool comChave, bool semLogin = false)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(metodo, new Uri(rota, UriKind.Relative));
        if (!semLogin)
        {
            Autenticar(request, contaId);
        }

        request.Content = corpo is null ? null : JsonContent.Create(corpo);
        ComChaveDeIdempotencia(request, comChave);

        return await client.SendAsync(request);
    }

    private static void ComChaveDeIdempotencia(HttpRequestMessage request, bool comChave)
    {
        if (comChave)
        {
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        }
    }

    private static void Autenticar(HttpRequestMessage request, string? contaId)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        if (contaId is not null)
        {
            request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, contaId);
        }
    }
}
