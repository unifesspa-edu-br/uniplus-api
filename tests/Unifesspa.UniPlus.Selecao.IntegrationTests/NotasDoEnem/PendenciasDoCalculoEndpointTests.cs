namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// A consulta de pendências pela rota, com o Postgres e a autorização reais, na configuração de <see cref="HostComCalculoDeTeste"/>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class PendenciasDoCalculoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Leandro = "leandro.pendencias";
    private const string Betina = "betina.pendencias";
    private readonly WebApplicationFactory<HostAssemblyMarker> _host = HostComCalculoDeTeste.Criar(fixture);

    public async Task InitializeAsync()
    {
        foreach (string conta in new[] { Leandro, Betina }) await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, conta);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact(DisplayName = "Cada página traz número, cursos e edições de quem tem a pendência, sem outro dado da pessoa")]
    public async Task Listar_DuasPaginas_UmaLinhaPorInscricao()
    {
        (Publicado publicado, Dictionary<int, Guid> inscricoes) = await PrepararAsync();
        await EscolherAsync(inscricoes[0], publicado.OfertaHumanisticaId, publicado.OfertaTecnologicaId);

        using HttpResponseMessage primeira = await GetAsync(Betina, Rota(publicado, "CONSULTA_AO_INEP_INCOMPLETA") + "&limit=1&include_total=true");
        using HttpResponseMessage segunda = await GetAsync(Betina, LinkDePaginacao.Proximo(primeira)!);
        JsonElement linha = await UnicaLinhaAsync(primeira);
        JsonElement outra = await UnicaLinhaAsync(segunda);

        DeveTrazerSoOsDadosDaPendencia(linha, "Pedagogia", "Medicina");
        DeveTrazerSoOsDadosDaPendencia(outra, "Medicina");
        new[] { linha, outra }.Select(static item => item.GetProperty("inscricaoId").GetGuid()).Should().Equal(inscricoes.Values.Order());
        primeira.Headers.GetValues("X-Total-Count").Should().Equal("2");
        primeira.Headers.CacheControl!.NoStore.Should().BeTrue();
        LinkDePaginacao.Proximo(segunda).Should().BeNull();
    }

    [Fact(DisplayName = "O acesso fica registrado para cada inscrição mostrada, e não para as que não apareceram")]
    public async Task Listar_RegistraCadaInscricaoMostrada()
    {
        (Publicado publicado, Dictionary<int, Guid> inscricoes) = await PrepararAsync();

        using HttpResponseMessage pagina = await GetAsync(Betina, Rota(publicado, "CONSULTA_AO_INEP_INCOMPLETA") + "&limit=1");

        pagina.StatusCode.Should().Be(HttpStatusCode.OK);
        RegistroDecisaoAcesso[] registros = [.. fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Concat(_host.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados).Distinct().Where(r => r.ProcessoId == publicado.ProcessoId && r.InscricaoId is not null)];
        registros.Should().ContainSingle().Which.InscricaoId.Should().Be(inscricoes.Values.Order().First());
        registros[0].Permissao.Should().Be(PermissaoSelecao.ClassificacaoConsultar.Codigo);
    }

    [Fact(DisplayName = "A causa que ninguém tem devolve lista vazia; a que falta ou não existe é recusada")]
    public async Task Listar_CausaVaziaOuInvalida()
    {
        (Publicado publicado, _) = await PrepararAsync();

        using HttpResponseMessage vazia = await GetAsync(Betina, Rota(publicado, "NOTA_DIVERGENTE"));
        using HttpResponseMessage semCausa = await GetAsync(Betina, Rota(publicado, string.Empty));
        using HttpResponseMessage desconhecida = await GetAsync(Betina, Rota(publicado, "OUTRA"));

        (await CorpoAsync(vazia, HttpStatusCode.OK)).GetArrayLength().Should().Be(0);
        foreach (HttpResponseMessage recusada in new[] { semCausa, desconhecida })
            (await CorpoAsync(recusada, HttpStatusCode.BadRequest)).GetRawText().Should().Contain("uniplus.selecao.classificacao.causa_da_pendencia_invalida");
    }

    [Fact(DisplayName = "Só a unidade da fase consulta: a dona do processo e o item inexistente respondem 404, e quem está inscrito, 403")]
    public async Task Listar_Acesso()
    {
        (Publicado publicado, Dictionary<int, Guid> inscricoes) = await PrepararAsync();
        await ConcederAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);

        (await StatusAsync(Leandro, Rota(publicado, "SEM_MODALIDADE"))).Should().Be(HttpStatusCode.NotFound);
        (await StatusAsync(Betina, Rota(publicado, "SEM_MODALIDADE", Guid.CreateVersion7()))).Should().Be(HttpStatusCode.NotFound);
        await using (AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope())
            await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Inscricoes.Where(i => i.Id == inscricoes[0]).ExecuteUpdateAsync(static s => s
                .SetProperty(static i => i.ContaId, Betina).SetProperty(static i => i.EmissorToken, TestAuthHandler.DefaultIssuer));
        (await StatusAsync(Betina, Rota(publicado, "SEM_MODALIDADE"))).Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "Com as inscrições abertas, a consulta diz até quando esperar, em vez de listar")]
    public async Task Listar_InscricoesAbertas_Recusa()
    {
        Publicado publicado = await SemearEPublicarSemDesignacaoAsync(fixture, fimDasInscricoes: DateTimeOffset.UtcNow.AddDays(5));
        await ConcederAsync(Betina, UnidadesDeTeste.Cga.OrigemId);

        using HttpResponseMessage resposta = await GetAsync(Betina, Rota(publicado, "SEM_MODALIDADE"));

        (await CorpoAsync(resposta, HttpStatusCode.UnprocessableEntity)).GetRawText().Should().Contain("uniplus.selecao.notas_do_enem.inscricoes_em_andamento");
    }

    private async Task EscolherAsync(Guid inscricao, Guid primeiraOpcao, Guid segundaOpcao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Inscricoes.Where(i => i.Id == inscricao).ExecuteUpdateAsync(s => s
            .SetProperty(static i => i.OfertaCursoId, primeiraOpcao).SetProperty(static i => i.OfertaCursoSegundaOpcaoId, segundaOpcao));
    }

    private static async Task<JsonElement> UnicaLinhaAsync(HttpResponseMessage resposta) =>
        (await CorpoAsync(resposta, HttpStatusCode.OK)).EnumerateArray().Should().ContainSingle().Which;

    private static void DeveTrazerSoOsDadosDaPendencia(JsonElement linha, params string[] cursos)
    {
        linha.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo("inscricaoId", "numeroInscricao", "cursos", "edicoes");
        linha.GetProperty("cursos").EnumerateArray().Select(static curso => curso.GetProperty("nome").GetString()).Should().Equal(cursos);
        linha.GetProperty("edicoes").EnumerateArray().Select(static edicao => edicao.GetString()).Should().Equal(Edicao);
    }

    private async Task<(Publicado Publicado, Dictionary<int, Guid> Inscricoes)> PrepararAsync()
    {
        Publicado publicado = await SemearEPublicarSemDesignacaoAsync(fixture);
        await ConcederAsync(Betina, UnidadesDeTeste.Cga.OrigemId);
        return (publicado, await ImportacaoDeNotasDeTeste.InscreverAsync(fixture, publicado, [0, 1], semSegundaOpcao: [1]));
    }

    private async Task ConcederAsync(string conta, Guid unidade)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.ClassificacaoConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(unidade));
    }

    private static string Rota(Publicado publicado, string causa, Guid? item = null) =>
        $"/api/selecao/processos-seletivos/{publicado.ProcessoId}/produtos-previstos/{item ?? HostComCalculoDeTeste.Resultado.Id}/calculos-da-classificacao/pendencias?causa={causa}";

    private async Task<HttpStatusCode> StatusAsync(string conta, string rota)
    {
        using HttpResponseMessage resposta = await GetAsync(conta, rota);
        return resposta.StatusCode;
    }

    private async Task<HttpResponseMessage> GetAsync(string conta, string rota)
    {
        using HttpClient cliente = _host.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(rota, UriKind.RelativeOrAbsolute));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(esperado, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        return json.RootElement.Clone();
    }
}
