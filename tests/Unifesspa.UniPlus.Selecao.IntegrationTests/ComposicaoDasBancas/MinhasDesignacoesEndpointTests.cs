namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

[Collection(CascadingCollection.Name)]
public sealed class MinhasDesignacoesEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Listar_SemAutenticacao_DevolveNaoAutorizado()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri("/api/selecao/minhas-designacoes", UriKind.Relative));

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Listar_ComDesignacoesDePessoasDiferentes_DevolveSomenteAsDaConta()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        PessoaDaBanca pessoa = NovaPessoa();
        DesignacaoNaBanca propria = await cenario.DesignarAsync(cenario.Banca, pessoa, FuncaoNaBanca.Integrante);
        DesignacaoNaBanca outra = await cenario.DesignarAsync(cenario.Banca, NovaPessoa(), FuncaoNaBanca.Integrante);
        using HttpResponseMessage resposta = await ConsultarAsync(pessoa);
        using JsonDocument lista = await LerListaAsync(resposta);
        lista.RootElement.GetArrayLength().Should().Be(1);
        lista.RootElement[0].GetProperty("designacaoId").GetGuid().Should().Be(propria.Id);
        (await resposta.Content.ReadAsStringAsync()).Should().NotContain(outra.Id.ToString());
    }

    [Fact]
    public async Task Listar_MesmaContaEmOutroEmissor_DevolveListaVazia()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        PessoaDaBanca pessoa = NovaPessoa();
        await cenario.DesignarAsync(cenario.Banca, pessoa, FuncaoNaBanca.Integrante);
        using HttpResponseMessage resposta = await ConsultarAsync(new PessoaDaBanca("outro-emissor", pessoa.ContaId));
        using JsonDocument lista = await LerListaAsync(resposta);
        lista.RootElement.GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Listar_DesignacaoEmMontagem_NaoADevolve()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        PessoaDaBanca pessoa = NovaPessoa();
        await cenario.IncluirEmMontagemAsync(cenario.Banca, pessoa, FuncaoNaBanca.Integrante);
        using HttpResponseMessage resposta = await ConsultarAsync(pessoa);
        using JsonDocument lista = await LerListaAsync(resposta);
        lista.RootElement.GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Listar_SubstituicaoEmCurso_IdentificaAsDuasSituacoes()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        await cenario.SubstituirAsync(cenario.Presidencia, cenario.VicePresidencia,
            PeriodoDaSubstituicao.Criar(agora.AddMinutes(-1), agora.AddMinutes(10)));
        using HttpResponseMessage titular = await ConsultarAsync(CenarioDeDesignacaoParaAutorizacao.Presidente);
        using HttpResponseMessage substituta = await ConsultarAsync(CenarioDeDesignacaoParaAutorizacao.Vice);
        using JsonDocument listaTitular = await LerListaAsync(titular);
        using JsonDocument listaSubstituta = await LerListaAsync(substituta);
        Item(listaTitular, cenario.Presidencia.Id).GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("SUBSTITUIDA");
        Item(listaSubstituta, cenario.VicePresidencia.Id).GetProperty("estaSubstituindo").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Listar_DesignacaoRevogada_ContinuaNaLista()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        PessoaDaBanca pessoa = NovaPessoa();
        DesignacaoNaBanca designacao = await cenario.DesignarAsync(cenario.Banca, pessoa, FuncaoNaBanca.Integrante);
        designacao.Revogar(CenarioDeDesignacaoParaAutorizacao.Presidente, DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await cenario.Contexto.SaveChangesAsync();
        using HttpResponseMessage resposta = await ConsultarAsync(pessoa);
        using JsonDocument lista = await LerListaAsync(resposta);
        Item(lista, designacao.Id).GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("REVOGADA");
    }

    [Fact]
    public async Task Listar_SemDesignacao_DevolveListaVazia()
    {
        using HttpResponseMessage resposta = await ConsultarAsync(NovaPessoa());
        using JsonDocument lista = await LerListaAsync(resposta);
        lista.RootElement.GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Listar_PessoasComNomesGravados_NaoDevolveOsNomes()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarCenarioAsync();
        PessoaDaBanca pessoa = new("emissor", Guid.NewGuid().ToString(), "NOME-DA-PROPRIA-PESSOA");
        PessoaDaBanca outra = new("emissor", Guid.NewGuid().ToString(), "NOME-DE-OUTRA-PESSOA");
        await cenario.DesignarAsync(cenario.Banca, pessoa, FuncaoNaBanca.Integrante);
        await cenario.DesignarAsync(cenario.Banca, outra, FuncaoNaBanca.Integrante);
        using HttpResponseMessage resposta = await ConsultarAsync(pessoa);
        using JsonDocument lista = await LerListaAsync(resposta);
        lista.RootElement.GetArrayLength().Should().Be(1);
        string corpo = await resposta.Content.ReadAsStringAsync();
        corpo.Should().NotContain("NOME-DA-PROPRIA-PESSOA").And.NotContain("NOME-DE-OUTRA-PESSOA");
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CriarCenarioAsync() =>
        CenarioDeDesignacaoParaAutorizacao.CriarAsync(() => CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);

    private static PessoaDaBanca NovaPessoa() => new("emissor", Guid.NewGuid().ToString());

    private async Task<HttpResponseMessage> ConsultarAsync(PessoaDaBanca pessoa)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri("/api/selecao/minhas-designacoes", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, pessoa.ContaId);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.IssuerHeader, pessoa.Emissor);
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.minhas-designacoes.v1+json");
        return await cliente.SendAsync(pedido);
    }

    private static async Task<JsonDocument> LerListaAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.GetValues("Cache-Control").Should().Contain("no-store");
        return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
    }

    private static JsonElement Item(JsonDocument lista, Guid id) =>
        lista.RootElement.EnumerateArray().Single(item => item.GetProperty("designacaoId").GetGuid() == id);
}
