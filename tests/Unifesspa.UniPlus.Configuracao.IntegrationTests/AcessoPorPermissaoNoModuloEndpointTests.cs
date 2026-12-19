namespace Unifesspa.UniPlus.Configuracao.IntegrationTests;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// Cada cadastro do módulo decide o acesso pela permissão concedida, e não pelo papel do token: quem tem a concessão
/// passa, o administrador da plataforma sem concessão e quem só tem a permissão de outro cadastro recebem 403, e sem
/// login é 401. A rota administrativa de cada recurso sai do código da permissão (<c>configuracao:{recurso}:{ação}</c>):
/// a manutenção é exercida por POST (ou PUT para modalidades), a consulta por GET e a manifestação pelo POST da sub-rota de manifestações.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class AcessoPorPermissaoNoModuloEndpointTests : IAsyncLifetime
{
    private const string Leandro = "leandro.viana";
    private const string Diogo = "diogo.souza";

    private readonly ConfiguracaoEndpointFixture _fixture;

    public AcessoPorPermissaoNoModuloEndpointTests(ConfiguracaoEndpointFixture fixture) => _fixture = fixture;

    public static TheoryData<PermissaoConfiguracao> Permissoes
    {
        get
        {
            TheoryData<PermissaoConfiguracao> dados = [];
            foreach (PermissaoConfiguracao permissao in Enum.GetValues<PermissaoConfiguracao>())
            {
                dados.Add(permissao);
            }

            return dados;
        }
    }

    // A permissão de unidade só abre o cadastro com concessão numa unidade; os testes dela estão em ConsultaDosModelosPelaUnidadeEndpointTests.
    public static TheoryData<PermissaoConfiguracao> PermissoesInstitucionais
    {
        get
        {
            TheoryData<PermissaoConfiguracao> dados = [];
            foreach (PermissaoConfiguracao permissao in Enum.GetValues<PermissaoConfiguracao>()
                .Where(static p => !CatalogoDePermissoes<PermissaoConfiguracao>.Obter(p).DeUnidade))
            {
                dados.Add(permissao);
            }

            return dados;
        }
    }

    public async Task InitializeAsync()
    {
        foreach (string contaId in new[] { Leandro, Diogo })
        {
            await ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, contaId);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory(DisplayName = "A concessão da permissão abre o cadastro")]
    [MemberData(nameof(PermissoesInstitucionais))]
    public async Task ComPermissao_Passa(PermissaoConfiguracao permissao)
    {
        Guid perfil = await ConcederAsync(permissao);

        using HttpResponseMessage resposta = await EnviarAsync(Leandro, permissao);

        resposta.StatusCode.Should().NotBe(HttpStatusCode.Forbidden, permissao.Codigo).And.NotBe(HttpStatusCode.Unauthorized, permissao.Codigo);
        string codigo = permissao.Codigo;
        List<RegistroDecisaoAcesso> decisoes = [.. _fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.PerfilId == perfil && r.Permissao == codigo)];
        // O permitido só publica registro a partir da sensibilidade pessoal; a operacional decide sem gravar.
        decisoes.Should().OnlyContain(r => r.Permitido, codigo);
        if (permissao.Requisito.Sensibilidade < ClassificacaoDeProtecao.Pessoal)
        {
            decisoes.Should().BeEmpty(codigo);
        }
    }

    [Fact(DisplayName = "A permissão de manter modalidades alcança a atualização")]
    public async Task ComPermissao_ModalidadeInexistente_RetornaNaoEncontrada()
    {
        await ConcederAsync(PermissaoConfiguracao.ModalidadesManter);
        using HttpResponseMessage resposta = await EnviarAsync(Leandro, PermissaoConfiguracao.ModalidadesManter);

        await RespostaDeNaoEncontrado.ConferirAsync(resposta, "uniplus.configuracao.modalidade.nao_encontrada");
    }

    // A permissão reservada à governança só chega pelo perfil de governança que a reúne: a aprovação, pelo de Representante
    // do controlador, e a consulta, pelo de Gestor de proteção de dados. As demais, por perfil comum.
    private async Task<Guid> ConcederAsync(PermissaoConfiguracao permissao)
    {
        IServiceProvider servicos = _fixture.Factory.Services;
        if (CatalogoDePermissoes<PermissaoConfiguracao>.Obter(permissao).ReservadaAGovernanca)
        {
            bool doGestorDeProtecaoDeDados = ComposicaoDaGovernanca.CodigosDe(PerfisDeSistema.GestorDeProtecaoDeDadosId).Contains(CodigoDePermissao.De(permissao.Codigo));
            await ConcessoesDeTeste.ConcederGovernancaAsync(servicos, Leandro, doGestorDeProtecaoDeDados ? TipoDeGovernanca.GestorDeProtecaoDeDados : TipoDeGovernanca.RepresentanteDoControlador);
            return doGestorDeProtecaoDeDados ? PerfisDeSistema.GestorDeProtecaoDeDadosId : PerfisDeSistema.RepresentanteDoControladorId;
        }

        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(servicos, permissao.Codigo);
        await ConcessoesDeTeste.ConcederAsync(servicos, Leandro, perfil);
        return perfil;
    }

    [Theory(DisplayName = "O administrador da plataforma sem concessão e a permissão de outro cadastro respondem 403")]
    [MemberData(nameof(PermissoesInstitucionais))]
    public async Task SemPermissao_403(PermissaoConfiguracao permissao)
    {
        PermissaoConfiguracao outra = permissao == PermissaoConfiguracao.CampiManter
            ? PermissaoConfiguracao.CursosManter
            : PermissaoConfiguracao.CampiManter;
        await ConcessoesDeTeste.ConcederPermissoesAsync(_fixture.Factory.Services, Leandro, outra.Codigo);

        using HttpResponseMessage administrador = await EnviarAsync(Diogo, permissao, "plataforma-admin");
        using HttpResponseMessage outroCadastro = await EnviarAsync(Leandro, permissao);

        administrador.StatusCode.Should().Be(HttpStatusCode.Forbidden, permissao.Codigo);
        outroCadastro.StatusCode.Should().Be(HttpStatusCode.Forbidden, permissao.Codigo);
        string codigo = permissao.Codigo;
        _fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados.Should().Contain(
            r => r.AtorContaId == Leandro && r.Permissao == codigo && !r.Permitido && r.MotivoNegativa == "sem_concessao_aplicavel",
            "toda negativa por falta de permissão é registrada, de qualquer sensibilidade");
    }

    [Theory(DisplayName = "Sem login a resposta é 401")]
    [MemberData(nameof(PermissoesInstitucionais))]
    public async Task SemLogin_401(PermissaoConfiguracao permissao)
    {
        using HttpResponseMessage resposta = await EnviarAsync(null, permissao);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized, permissao.Codigo);
    }

    private async Task<HttpResponseMessage> EnviarAsync(string? contaId, PermissaoConfiguracao permissao, string? papel = null)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = CriarPedido(permissao);
        if (contaId is not null)
        {
            Autenticar(request, contaId, papel);
        }

        return await client.SendAsync(request);
    }

    private static HttpRequestMessage CriarPedido(PermissaoConfiguracao permissao)
    {
        bool consulta = permissao.Acao == "consultar" || permissao == PermissaoConfiguracao.ListasDeConferenciaConsultarNaUnidade;
        bool modalidade = permissao == PermissaoConfiguracao.ModalidadesManter;
        Guid id = Guid.NewGuid();
        HttpRequestMessage request = new(consulta ? HttpMethod.Get : modalidade ? HttpMethod.Put : HttpMethod.Post,
            modalidade ? new Uri($"/api/configuracao/admin/modalidades/{id}", UriKind.Relative) : Rota(permissao));
        request.Content = consulta ? null : modalidade ? JsonContent.Create(new { id, nome = "Modalidade de teste" }) : JsonContent.Create(new { });
        if (modalidade)
        {
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        }

        return request;
    }

    // A manifestação tem a sub-rota própria; sem ela, o POST cairia na decisão, que confere a permissão de aprovar.
    private static Uri Rota(PermissaoConfiguracao permissao) => new(
        permissao.Acao == "manifestar" ? $"/api/configuracao/admin/{RotaDoRecurso(permissao.Resource)}/manifestacoes" : $"/api/configuracao/admin/{RotaDoRecurso(permissao.Resource)}",
        UriKind.Relative);

    private static string RotaDoRecurso(string recurso) => recurso switch
    {
        "base-legal-do-fada" => "bases-legais-fada",
        _ => recurso,
    };

    private static void Autenticar(HttpRequestMessage request, string contaId, string? papel)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, contaId);
        if (papel is not null)
        {
            request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, papel);
        }
    }
}
