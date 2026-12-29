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
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Suplente que só consta na portaria: uma recusa não grava a designação nem a substituição (UNI-REQ-0276).</summary>
[Collection(CascadingCollection.Name)]
public sealed class SuplenteDaPortariaNaSubstituicaoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Substituir_SuplenteAcimaDoDeclarado_RecusaSemGravarDesignacaoNemSubstituicao()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        VinculosDaBanca banca = await c.DesignarNaEtapaAsync();
        Guid substituida = (await c.DesignacoesDaBancaAsync(banca.BancaId)).Single().Id;
        int antes = (await c.DesignacoesDaBancaAsync(banca.BancaId)).Length;
        Guid pessoa = (await c.IncluirNaPortariaAsync(NovaPessoa(), banca.BancaId)).Id;
        using HttpResponseMessage resposta = await SubstituirAsync(c, banca, await ConcederAsync(), PedidoComSuplente(substituida, pessoa));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("suplentes_acima_do_declarado");
        await ConferirNadaGravadoAsync(c, banca, antes);
    }

    [Fact]
    public async Task Substituir_SuplenteQueNaoConstaNaPortaria_RecusaSemGravarNada()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        VinculosDaBanca banca = await c.DesignarNaEtapaAsync();
        Guid substituida = (await c.DesignacoesDaBancaAsync(banca.BancaId)).Single().Id;
        using HttpResponseMessage resposta = await SubstituirAsync(c, banca, await ConcederAsync(), PedidoComSuplente(substituida, Guid.NewGuid()));
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.portaria.pessoa_nao_encontrada");
        await ConferirNadaGravadoAsync(c, banca, 1);
    }

    [Fact]
    public async Task Substituir_SuplenteDaPortariaDentroDoMaximo_IncluiDesignaERegistraASubstituicaoNaMesmaChamada()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync(comSegundaBancaDeEtapa: true);
        VinculosDaBanca banca = await c.BancaDaEtapaAsync(TipoDeBanca.Heteroidentificacao);
        DesignacaoNaBanca substituida = await DesignarComposicaoCompletaAsync(c, banca);
        Guid pessoa = (await c.IncluirNaPortariaAsync(NovaPessoa(), banca.BancaId)).Id;
        using HttpResponseMessage resposta = await SubstituirAsync(c, banca, await ConcederAsync(), PedidoComSuplente(substituida.Id, pessoa));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        Guid id = JsonSerializer.Deserialize<Guid>(await resposta.Content.ReadAsStringAsync());
        await ConferirOsTresEfeitosAsync(c, banca, id, substituida.Id);
    }

    private static async Task<DesignacaoNaBanca> DesignarComposicaoCompletaAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca)
    {
        await c.DesignarAsync(banca, NovaPessoa(), FuncaoNaBanca.Presidencia);
        await c.DesignarAsync(banca, NovaPessoa(), FuncaoNaBanca.VicePresidencia);
        return await c.DesignarAsync(banca, NovaPessoa(), FuncaoNaBanca.Integrante);
    }

    private static PessoaDaBanca NovaPessoa() => new("emissor", Guid.NewGuid().ToString());

    private static async Task ConferirOsTresEfeitosAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, Guid substituicaoId, Guid substituidaId)
    {
        DesignacaoNaBanca suplente = (await c.DesignacoesDaBancaAsync(banca.BancaId)).Single(d => d.Titularidade == TitularidadeNaBanca.Suplente);
        suplente.DesignadaEm.Should().NotBeNull();
        suplente.PortariaId.Should().Be(c.PortariaId);
        SubstituicaoNaBanca? substituicao = await c.SubstituicaoAsync(substituicaoId);
        substituicao.Should().NotBeNull();
        (substituicao!.DesignacaoSubstituidaId, substituicao.DesignacaoSubstitutaId).Should().Be((substituidaId, suplente.Id));
    }

    private static async Task ConferirNadaGravadoAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, int designacoesAntes)
    {
        (await c.DesignacoesDaBancaAsync(banca.BancaId)).Should().HaveCount(designacoesAntes);
        (await c.SubstituicoesDaBancaAsync(banca.BancaId)).Should().Be(0);
    }

    private static object PedidoComSuplente(Guid substituida, Guid pessoaDaPortariaId) => new
    {
        designacaoSubstituidaId = substituida,
        designacaoSubstitutaId = (Guid?)null,
        inicio = DateTimeOffset.UtcNow.AddMinutes(-1),
        fim = DateTimeOffset.UtcNow.AddHours(1),
        motivo = "motivo reservado",
        pessoaDaPortariaId,
    };

    private async Task<HttpResponseMessage> SubstituirAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, string conta, object corpo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{c.ProcessoId}/fases/{banca.FaseId}/etapas/{banca.EtapaId}/bancas/{banca.BancaId}/substituicoes", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(corpo);
        return await cliente.SendAsync(pedido);
    }

    private async Task<string> ConcederAsync()
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.BancasDesignar.Codigo, PermissaoSelecao.BancasConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return conta;
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CriarCenarioAsync(bool comSegundaBancaDeEtapa = false) =>
        CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, 3650, comSegundaBancaDeEtapa);

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }
}
