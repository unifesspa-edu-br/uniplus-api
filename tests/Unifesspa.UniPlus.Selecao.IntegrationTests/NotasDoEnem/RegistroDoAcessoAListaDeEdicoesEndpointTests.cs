namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// A lista de edições do ENEM é um pedido que entra no registro de acesso, como o pedido sobre uma só edição: a consulta
/// permitida e a recusa gravam o desfecho com a banca da fase e a unidade que a conduz, e o registro que não se grava
/// interrompe a resposta em vez de entregar a lista sem trilha.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class RegistroDoAcessoAListaDeEdicoesEndpointTests(CascadingFixture fixture)
{
    private static string NovaConta() => $"lista.edicoes.{Guid.NewGuid():N}";

    private static string Rota(Publicado p) =>
        $"/api/selecao/processos-seletivos/{p.ProcessoId}/etapas/{p.EtapaDoEnemId}/edicoes-do-enem";

    private async Task ConcederNaUnidadeDaFaseAsync(string conta)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [PermissaoSelecao.EnviosDoInepConsultar.Codigo]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
    }

    private Task<DesignacaoNaBanca> DesignarAsync(string conta, Publicado p) =>
        ProcessoDoEnemPublicadoDeTeste.DesignarAsync(
            fixture, p.ProcessoId, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), FuncaoNaBanca.Integrante);

    private static async Task<HttpResponseMessage> ListarAsync(WebApplicationFactory<HostAssemblyMarker> fabrica, string conta, string rota)
    {
        using HttpClient client = fabrica.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(rota, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await client.SendAsync(request);
    }

    private List<RegistroDecisaoAcesso> RegistrosDaConta(string conta, Guid processoId) =>
    [
        .. fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.AtorContaId == conta && r.ProcessoId == processoId && r.Permissao == PermissaoSelecao.EnviosDoInepConsultar.Codigo),
    ];

    private static void ConferirRegistroNaBancaDaFase(RegistroDecisaoAcesso registro, ResultadoDoAcesso resultado)
    {
        registro.Resultado.Should().Be(resultado);
        registro.ResourceTipo.Should().Be(ResourceTiposSelecao.BancaDaFase);
        registro.UnidadeProprietariaId.Should().Be(UnidadesDeTeste.Ceps.OrigemId);
        registro.Sensibilidade.Should().BeEquivalentTo("PESSOAL");
    }

    [Fact(DisplayName = "a lista permitida grava um registro permitido do pedido, na banca da fase e na unidade que a conduz")]
    public async Task Listar_Permitida_RegistraOPedido()
    {
        Publicado p = await SemearEPublicarSemDesignacaoAsync(fixture);
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta);
        await DesignarAsync(conta, p);

        using HttpResponseMessage resposta = await ListarAsync(fixture.Factory, conta, Rota(p));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        ConferirRegistroNaBancaDaFase(RegistrosDaConta(conta, p.ProcessoId).Should().ContainSingle().Subject, ResultadoDoAcesso.Permitido);
    }

    [Fact(DisplayName = "a lista recusada por falta de designação à banca grava um registro negado, na banca da fase, e responde 404")]
    public async Task Listar_SemDesignacao_RegistraARecusa()
    {
        Publicado p = await SemearEPublicarSemDesignacaoAsync(fixture);
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta);

        using HttpResponseMessage resposta = await ListarAsync(fixture.Factory, conta, Rota(p));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        RegistroDecisaoAcesso registro = RegistrosDaConta(conta, p.ProcessoId).Should().ContainSingle().Subject;
        ConferirRegistroNaBancaDaFase(registro, ResultadoDoAcesso.Negado);
        registro.MotivoNegativa.Should().NotBeNullOrEmpty();
    }

    [Fact(DisplayName = "o processo que não existe responde 404 sem nenhum registro, porque não há banca a nomear")]
    public async Task Listar_ProcessoInexistente_NaoRegistra()
    {
        Publicado p = await SemearEPublicarSemDesignacaoAsync(fixture);
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta);
        string rota = $"/api/selecao/processos-seletivos/{Guid.CreateVersion7()}/etapas/{p.EtapaDoEnemId}/edicoes-do-enem";

        using HttpResponseMessage resposta = await ListarAsync(fixture.Factory, conta, rota);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.AtorContaId == conta).Should().BeEmpty();
    }

    [Fact(DisplayName = "o registro que não se grava interrompe a lista com 503, sem entregar as edições")]
    public async Task Listar_RegistroNaoGravado_NaoEntregaALista()
    {
        Publicado p = await SemearEPublicarSemDesignacaoAsync(fixture);
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta);
        await DesignarAsync(conta, p);
        await using WebApplicationFactory<HostAssemblyMarker> semRegistro = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalha>())));

        using HttpResponseMessage resposta = await ListarAsync(semRegistro, conta, Rota(p));

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await resposta.Content.ReadAsStringAsync()).Should().NotContain("\"edicao\"");
    }

    private sealed class RegistroQueFalha : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("o registro não pôde ser gravado"));
    }
}
