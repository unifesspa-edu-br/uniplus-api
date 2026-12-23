namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>
/// Os recursos administrativos do módulo decidem o acesso pela permissão concedida, e não pelo papel do token: quem tem
/// a concessão passa, o administrador da plataforma sem concessão e quem só tem a permissão de outro recurso não, e sem
/// login é 401. O recurso do processo recusa com o 404 do processo inexistente; o institucional, com 403.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class AcessoPorPermissaoNoModuloEndpointTests : IAsyncLifetime
{
    private const string Leandro = "leandro.viana";
    private const string Diogo = "diogo.souza";
    private const string Marcos = "marcos.lima";
    private const string Etapa = "11111111-1111-1111-1111-111111111111";

    private readonly CascadingFixture _fixture;

    public AcessoPorPermissaoNoModuloEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    public static TheoryData<string, string, string, PermissaoSelecao> RecursosDoProcesso => new()
    {
        { "formulários", "PUT", "/api/selecao/admin/processos-seletivos/{p}/formularios/INSCRICAO", PermissaoSelecao.ProcessosConfigurar },
        { "cronograma de fases", "PUT", "/api/selecao/processos-seletivos/{p}/cronograma-fases", PermissaoSelecao.ProcessosConfigurar },
        { "produtos previstos", "GET", "/api/selecao/processos-seletivos/{p}/produtos-previstos", PermissaoSelecao.ProcessosAcompanhar },
        { "atos (consulta)", "GET", "/api/selecao/processos-seletivos/{p}/atos", PermissaoSelecao.ProcessosAcompanhar },
        { "ato (consulta)", "GET", "/api/selecao/processos-seletivos/{p}/atos/0199a000-0000-7000-8000-0000000000a1", PermissaoSelecao.ProcessosAcompanhar },
        { "atos (publicação)", "POST", "/api/selecao/processos-seletivos/{p}/atos", PermissaoSelecao.ProcessosPublicar },
        { "documentos a publicar", "GET", "/api/selecao/processos-seletivos/{p}/documentos-a-publicar", PermissaoSelecao.ProcessosPublicar },
        { "envios ao INEP", "GET", "/api/selecao/processos-seletivos/{p}/etapas/" + Etapa + "/edicoes-do-enem/2024/envios-ao-inep", PermissaoSelecao.EnviosDoInepConsultar },
        { "notas do ENEM", "GET", "/api/selecao/processos-seletivos/{p}/etapas/" + Etapa + "/edicoes-do-enem/2024/lotes-de-notas", PermissaoSelecao.LotesDoRetornoDoInepConsultar },
    };

    public static TheoryData<string, string, string, PermissaoSelecao> RecursosInstitucionais => new()
    {
        { "obrigatoriedades legais", "POST", "/api/selecao/admin/obrigatoriedades-legais", PermissaoSelecao.ObrigatoriedadesLegaisManter },
        { "catálogo de regras", "GET", "/api/selecao/regras-catalogo", PermissaoSelecao.RegrasCatalogoConsultar },
        { "leiautes do INEP", "GET", "/api/selecao/leiautes-de-arquivo-do-inep", PermissaoSelecao.LeiautesInepConsultar },
    };

    public async Task InitializeAsync()
    {
        foreach (string contaId in new[] { Leandro, Diogo, Marcos })
        {
            await ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, contaId);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory(DisplayName = "Recurso do processo: a permissão na unidade dona abre")]
    [MemberData(nameof(RecursosDoProcesso))]
    public async Task Processo_ComPermissao_Passa(string recurso, string metodo, string rota, PermissaoSelecao permissao)
    {
        (Guid processo, Guid unidade) = await SemearAsync();
        await ConcederNaUnidadeAsync(Leandro, unidade, permissao);

        using HttpResponseMessage resposta = await EnviarAsync(Leandro, metodo, Caminho(rota, processo));

        ChegouAoRecurso(resposta, processo, permissao, Motivo(recurso, permissao));
    }

    [Theory(DisplayName = "Recurso do processo: o administrador da plataforma sem concessão e a permissão de outro recurso respondem 404")]
    [MemberData(nameof(RecursosDoProcesso))]
    public async Task Processo_SemPermissao_404(string recurso, string metodo, string rota, PermissaoSelecao permissao)
    {
        (Guid processo, Guid unidade) = await SemearAsync();
        await ConcederNaUnidadeAsync(Leandro, unidade, PermissaoSelecao.InscricoesConsultar);
        string caminho = Caminho(rota, processo);
        string motivo = Motivo(recurso, permissao);

        using HttpResponseMessage administrador = await EnviarAsync(Diogo, metodo, caminho, "plataforma-admin");
        using HttpResponseMessage outroRecurso = await EnviarAsync(Leandro, metodo, caminho);

        administrador.StatusCode.Should().Be(HttpStatusCode.NotFound, motivo);
        outroRecurso.StatusCode.Should().Be(HttpStatusCode.NotFound, motivo);
        string corpo = await administrador.Content.ReadAsStringAsync();
        corpo.Should().Contain(RecusaDoInexistente(recurso)).And.NotContain(processo.ToString());
    }

    [Fact(DisplayName = "A retificação exige as duas permissões: só configurar e só publicar recebem a recusa do processo, e com as duas a requisição chega ao recurso")]
    public async Task Retificacao_ExigeConfigurarEPublicar()
    {
        (Guid processo, Guid unidade) = await SemearAsync();
        string rota = $"/api/selecao/processos-seletivos/{processo}/retificacoes";
        await ConcederNaUnidadeAsync(Leandro, unidade, PermissaoSelecao.ProcessosPublicar);
        await ConcederNaUnidadeAsync(Diogo, unidade, PermissaoSelecao.ProcessosConfigurar);
        await ConcederNaUnidadeAsync(Marcos, unidade, PermissaoSelecao.ProcessosPublicar, PermissaoSelecao.ProcessosConfigurar);

        using HttpResponseMessage soPublica = await EnviarAsync(Leandro, "POST", rota);
        using HttpResponseMessage soConfigura = await EnviarAsync(Diogo, "POST", rota);
        using HttpResponseMessage comAsDuas = await EnviarAsync(Marcos, "POST", rota);

        soPublica.StatusCode.Should().Be(HttpStatusCode.NotFound, "falta a permissão de configurar, e o processo recusa como o inexistente");
        soConfigura.StatusCode.Should().Be(HttpStatusCode.NotFound, "falta a permissão de publicar, e o processo recusa como o inexistente");
        comAsDuas.StatusCode.Should().NotBe(HttpStatusCode.NotFound).And.NotBe(HttpStatusCode.Forbidden).And.NotBe(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Publicação do item previsto: sem login responde 401")]
    public async Task PublicacaoDoItemPrevisto_SemLogin_401()
    {
        (Guid processo, _) = await SemearAsync();
        string rota = $"/api/selecao/processos-seletivos/{processo}/produtos-previstos/{Guid.CreateVersion7()}/publicacoes";

        using HttpResponseMessage semLogin = await EnviarAsync(null, "POST", rota);

        semLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory(DisplayName = "Documentos da fase: sem login responde 401 em todas as rotas")]
    [InlineData("GET", "")]
    [InlineData("POST", "")]
    [InlineData("POST", "/0199a000-0000-7000-8000-0000000000d1/confirmacao")]
    [InlineData("DELETE", "/0199a000-0000-7000-8000-0000000000d1")]
    [InlineData("GET", "/0199a000-0000-7000-8000-0000000000d1/acesso")]
    public async Task DocumentosDaFase_SemLogin_401(string metodo, string caminho)
    {
        (Guid processo, _) = await SemearAsync();
        string rota = $"/api/selecao/processos-seletivos/{processo}/fases/{Guid.CreateVersion7()}/documentos-a-publicar{caminho}";

        using HttpResponseMessage semLogin = await EnviarAsync(null, metodo, rota);

        semLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory(DisplayName = "Recurso do processo: sem login responde 401")]
    [MemberData(nameof(RecursosDoProcesso))]
    public async Task Processo_SemLogin_401(string recurso, string metodo, string rota, PermissaoSelecao permissao)
    {
        (Guid processo, _) = await SemearAsync();

        using HttpResponseMessage resposta = await EnviarAsync(null, metodo, Caminho(rota, processo));

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized, Motivo(recurso, permissao));
    }

    [Theory(DisplayName = "Recurso institucional: a concessão abre")]
    [MemberData(nameof(RecursosInstitucionais))]
    public async Task Institucional_ComPermissao_Passa(string recurso, string metodo, string rota, PermissaoSelecao permissao)
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(_fixture.Factory.Services, Leandro, permissao.Codigo);

        using HttpResponseMessage resposta = await EnviarAsync(Leandro, metodo, rota);

        resposta.StatusCode.Should().NotBe(HttpStatusCode.Forbidden, Motivo(recurso, permissao)).And.NotBe(HttpStatusCode.Unauthorized, Motivo(recurso, permissao));
    }

    [Theory(DisplayName = "Recurso institucional: o administrador da plataforma sem concessão e a permissão de outro recurso respondem 403")]
    [MemberData(nameof(RecursosInstitucionais))]
    public async Task Institucional_SemPermissao_403(string recurso, string metodo, string rota, PermissaoSelecao permissao)
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(
            _fixture.Factory.Services, Leandro, PermissaoSelecao.MotivosDeDecisaoManter.Codigo);

        using HttpResponseMessage administrador = await EnviarAsync(Diogo, metodo, rota, "plataforma-admin");
        using HttpResponseMessage outroRecurso = await EnviarAsync(Leandro, metodo, rota);

        administrador.StatusCode.Should().Be(HttpStatusCode.Forbidden, Motivo(recurso, permissao));
        outroRecurso.StatusCode.Should().Be(HttpStatusCode.Forbidden, Motivo(recurso, permissao));
    }

    [Theory(DisplayName = "Recurso institucional: sem login responde 401")]
    [MemberData(nameof(RecursosInstitucionais))]
    public async Task Institucional_SemLogin_401(string recurso, string metodo, string rota, PermissaoSelecao permissao)
    {
        using HttpResponseMessage resposta = await EnviarAsync(null, metodo, rota);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized, Motivo(recurso, permissao));
    }

    // A consulta de um ato responde a falta de acesso como o ato inexistente; os demais recursos, como o processo inexistente.
    private static string RecusaDoInexistente(string recurso) =>
        recurso == "ato (consulta)" ? "Ato do processo não encontrado." : "Processo seletivo não encontrado.";

    private static string Motivo(string recurso, PermissaoSelecao permissao) => $"{recurso} ({permissao.Codigo})";

    private static string Caminho(string rota, Guid processo)
    {
        ArgumentNullException.ThrowIfNull(rota);
        return rota.Replace("{p}", processo.ToString(), StringComparison.Ordinal);
    }

    private void ChegouAoRecurso(HttpResponseMessage resposta, Guid processo, PermissaoSelecao permissao, string motivo)
    {
        resposta.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized, motivo).And.NotBe(HttpStatusCode.Forbidden, motivo);
        string codigo = permissao.Codigo;
        List<RegistroDecisaoAcesso> decisoes = [.. _fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.ProcessoId == processo && r.Permissao == codigo)];
        // Só a permissão de sensibilidade pessoal ou maior publica registro; a operacional decide sem gravar.
        decisoes.Should().OnlyContain(r => r.Permitido, motivo);
    }

    private async Task<(Guid ProcessoId, Guid UnidadeId)> SemearAsync()
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Acesso por permissão {Guid.CreateVersion7()}" });
        Guid unidade = await db.ProcessosSeletivos.AsNoTracking()
            .Where(p => p.Id == processo.Id).Select(p => p.UnidadeAdministradoraOrigemId).SingleAsync();
        return (processo.Id, unidade);
    }

    private async Task ConcederNaUnidadeAsync(string contaId, Guid unidade, params PermissaoSelecao[] permissoes)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(_fixture.Factory.Services, [.. permissoes.Select(static p => p.Codigo)]);
        await ConcessoesDeTeste.ConcederAsync(_fixture.Factory.Services, contaId, perfil, EscopoDaConcessao.DaUnidade(unidade));
    }

    private async Task<HttpResponseMessage> EnviarAsync(string? contaId, string metodo, string rota, string? papel = null)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(new HttpMethod(metodo), new Uri(rota, UriKind.Relative));
        if (metodo != "GET")
        {
            request.Content = JsonContent.Create(new { });
        }

        IdentificarConta(request, contaId, papel);

        return await client.SendAsync(request);
    }

    private static void IdentificarConta(HttpRequestMessage request, string? contaId, string? papel)
    {
        if (contaId is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, contaId);
            if (papel is not null)
            {
                request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, papel);
            }
        }
    }
}
