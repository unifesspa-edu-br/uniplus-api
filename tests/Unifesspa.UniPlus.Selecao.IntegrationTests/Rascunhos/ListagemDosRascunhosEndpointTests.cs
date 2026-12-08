namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Paginacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class ListagemDosRascunhosEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Rota = ClienteDoRascunhoDeTeste.Rota;
    private readonly string _conta = $"conta.teste.{Guid.NewGuid():N}";
    private readonly Guid _unidade = Guid.NewGuid();
    private readonly List<Guid> _rascunhos = [];
    private readonly ApoioDosCursoresDeSelecao _apoio = new(fixture);

    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await DescarteDosRascunhosDaListagem.RemoverAsync(banco, banco.RascunhosDeProcessosSeletivos.Where(r => _rascunhos.Contains(r.Id)));
        await _apoio.RemoverSemeadosAsync();
    }

    [Fact]
    public async Task Listar_SemAutenticacao_RespondeNaoAutorizado()
    {
        using HttpClient cliente = _apoio.Anonimo();
        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(Rota, UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Listar_SemConcessao_RetornaListaVazia()
    {
        await SemearAsync(_unidade);
        using HttpResponseMessage resposta = await ListarAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ItensAsync(resposta)).Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_RascunhoDeOutraUnidade_NaoAlteraRespostaOuPaginacao()
    {
        await _apoio.ConcederConfiguracaoAsync(_conta, _unidade);
        Guid[] ids = [await SemearAsync(_unidade), await SemearAsync(_unidade)];
        using ConsultaPaginada consulta = new(_apoio.Cliente(_conta), Rota);
        IReadOnlyList<Guid> antes = await consulta.PercorrerAsync(string.Empty, 1);
        List<(string?, string?)> navegacao = await NavegacaoAsync(consulta);
        using HttpResponseMessage paginaAntes = await ListarAsync("?limit=1");
        using HttpResponseMessage amplaAntes = await ListarAsync("?limit=10");
        await SemearAsync(Guid.NewGuid());
        (await consulta.PercorrerAsync(string.Empty, 1)).Should().Equal(antes).And.Equal(ids.Order());
        (await NavegacaoAsync(consulta)).Should().Equal(navegacao);
        await ConferirPaginasAsync(paginaAntes, amplaAntes);
    }

    private async Task ConferirPaginasAsync(HttpResponseMessage antes, HttpResponseMessage amplaAntes)
    {
        using HttpResponseMessage depois = await ListarAsync("?limit=1");
        using HttpResponseMessage amplaDepois = await ListarAsync("?limit=10");
        (await depois.Content.ReadAsStringAsync()).Should().Be(await antes.Content.ReadAsStringAsync());
        depois.Headers.GetValues("X-Page-Size").Should().Equal(antes.Headers.GetValues("X-Page-Size"));
        await ConferirLinksEquivalentesAsync(antes, depois);
        (await amplaDepois.Content.ReadAsStringAsync()).Should().Be(await amplaAntes.Content.ReadAsStringAsync());
        amplaDepois.Headers.GetValues("X-Page-Size").Should().Equal(amplaAntes.Headers.GetValues("X-Page-Size"));
        LinkDePaginacao.Proximo(amplaAntes).Should().BeNull();
        LinkDePaginacao.Proximo(amplaDepois).Should().BeNull();
        LinkDePaginacao.Anterior(amplaDepois).Should().Be(LinkDePaginacao.Anterior(amplaAntes));
    }

    private async Task<List<(string?, string?)>> NavegacaoAsync(ConsultaPaginada consulta)
    {
        List<(string?, string?)> paginas = [];
        string? endereco = Rota + "?limit=1";
        while (endereco is not null)
        {
            using HttpResponseMessage pagina = await consulta.ObterAsync(endereco);
            pagina.StatusCode.Should().Be(HttpStatusCode.OK);
            string? proximo = LinkDePaginacao.Proximo(pagina);
            paginas.Add((await ResumoDoLinkAsync(LinkDePaginacao.Anterior(pagina)), await ResumoDoLinkAsync(proximo)));
            endereco = proximo;
        }
        return paginas;
    }

    private async Task<string?> ResumoDoLinkAsync(string? link)
    {
        if (link is null) return null;
        ConteudoDoCursor cursor = await new CursoresDeTeste(fixture.Factory.Services).DecifrarAsync(link);
        return $"{cursor.Payload.After}:{cursor.Resumo}";
    }

    private async Task ConferirLinksEquivalentesAsync(HttpResponseMessage antes, HttpResponseMessage depois)
    {
        string primeiro = LinkDePaginacao.Proximo(antes)!;
        string segundo = LinkDePaginacao.Proximo(depois)!;
        CursoresDeTeste cursores = new(fixture.Factory.Services);
        ConteudoDoCursor original = await cursores.DecifrarAsync(primeiro);
        ConteudoDoCursor atual = await cursores.DecifrarAsync(segundo);
        atual.Payload.After.Should().Be(original.Payload.After);
        atual.Resumo.Should().Be(original.Resumo);
        LinkDePaginacao.Anterior(depois).Should().Be(LinkDePaginacao.Anterior(antes));
    }

    [Fact]
    public async Task Listar_ConcessaoEmDuasUnidades_MostraAmbas()
    {
        Guid outra = Guid.NewGuid();
        await _apoio.ConcederConfiguracaoAsync(_conta, _unidade, outra);
        Guid primeiro = await SemearAsync(_unidade);
        Guid segundo = await SemearAsync(outra);
        using HttpResponseMessage resposta = await ListarAsync();
        (await ItensAsync(resposta)).Select(i => i.GetProperty("id").GetGuid()).Should().BeEquivalentTo([primeiro, segundo]);
    }

    [Fact]
    public async Task Listar_ConcessaoRemovida_NaoMostraRascunhosNoPedidoSeguinte()
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.ProcessosConfigurar.Codigo);
        Guid concessao = await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, _conta, perfil, EscopoDaConcessao.DaUnidade(_unidade));
        await SemearAsync(_unidade);
        using HttpResponseMessage antes = await ListarAsync();
        (await ItensAsync(antes)).Should().ContainSingle();
        await RevogarAsync(concessao);
        using HttpResponseMessage depois = await ListarAsync();
        (await ItensAsync(depois)).Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_RascunhoSemNome_MostraNomeNuloESomenteLinksDeLeitura()
    {
        await _apoio.ConcederConfiguracaoAsync(_conta, _unidade);
        await SemearAsync(_unidade);
        using HttpResponseMessage resposta = await ListarAsync();
        JsonElement item = (await ItensAsync(resposta)).Single();
        item.GetProperty("nome").ValueKind.Should().Be(JsonValueKind.Null);
        item.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(
            ["id", "nome", "unidadeAdministradoraOrigemId", "revisao", "atualizadoEm", "_links"]);
        item.GetProperty("_links").EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(
            ["self", "conformidade", "conformidade_legal"]);
    }

    [Fact]
    public async Task Listar_NavegacaoEmAmbasAsDirecoes_NaoPulaNemRepete()
    {
        await _apoio.ConcederConfiguracaoAsync(_conta, _unidade);
        Guid[] ids = [await SemearAsync(_unidade), await SemearAsync(_unidade), await SemearAsync(_unidade)];
        using ConsultaPaginada consulta = new(_apoio.Cliente(_conta), Rota);
        IReadOnlyList<Guid> percurso = await consulta.PercorrerAsync(string.Empty, 1);
        percurso.Should().Equal(ids.Order());
        string anterior = await consulta.AnteriorDaSegundaAsync(string.Empty);
        using HttpResponseMessage pagina = await consulta.ObterAsync(anterior);
        (await ItensAsync(pagina)).Single().GetProperty("id").GetGuid().Should().Be(percurso[0]);
    }

    [Fact]
    public async Task Listar_CursorDeOutraPessoa_RecusaSemItens()
    {
        string outra = $"conta.teste.{Guid.NewGuid():N}";
        await _apoio.ConcederConfiguracaoAsync(_conta, _unidade);
        await _apoio.ConcederConfiguracaoAsync(outra, _unidade);
        await SemearAsync(_unidade);
        await SemearAsync(_unidade);
        using ProvaDoCursor prova = _apoio.Prova(_apoio.Cliente(_conta), Rota);
        using HttpClient cliente = _apoio.Cliente(outra);
        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(await prova.ProximoAsync(string.Empty), UriKind.RelativeOrAbsolute));
        await RecusaDeCursor.Invalida.ConferirAsync(resposta);
        (await ClienteDoRascunhoDeTeste.Corpo(resposta)).ValueKind.Should().Be(JsonValueKind.Object);
    }

    [Fact]
    public async Task Listar_UnidadesMudamEntrePaginas_RecusaCursor()
    {
        await _apoio.ConcederConfiguracaoAsync(_conta, _unidade);
        await SemearAsync(_unidade);
        await SemearAsync(_unidade);
        using ProvaDoCursor prova = _apoio.Prova(_apoio.Cliente(_conta), Rota);
        string proximo = await prova.ProximoAsync(string.Empty);
        await _apoio.ConcederConfiguracaoAsync(_conta, Guid.NewGuid());
        await prova.ConfereRecusaPorDivergenciaAsync(proximo);
    }

    [Fact]
    public async Task Listar_LimiteInvalido_Responde422()
    {
        using HttpResponseMessage resposta = await ListarAsync("?limit=0");
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ClienteDoRascunhoDeTeste.Corpo(resposta)).GetProperty("code").GetString().Should().Be("uniplus.cursor.limit_invalido");
    }

    [Fact]
    public async Task Listar_VersaoDeMidiaDesconhecida_Responde406()
    {
        using HttpClient cliente = _apoio.Cliente(_conta);
        cliente.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.uniplus.resumo-de-rascunho-de-processo-seletivo.v999+json");
        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(Rota, UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.NotAcceptable);
    }

    [Fact]
    public async Task Listar_ConsultasDasPaginas_NaoLeemDocumento()
    {
        await _apoio.ConcederConfiguracaoAsync(_conta, _unidade);
        await SemearAsync(_unidade);
        await SemearAsync(_unidade);
        await SemearAsync(_unidade);
        CapturadorDeConsultas captura = new();
        using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(captura))));
        using HttpClient cliente = host.CreateClient();
        await ConsultarDuasPaginasAsync(cliente);
        captura.Comandos.Should().HaveCountGreaterThan(1).And.OnlyContain(sql => !sql.Contains("documento", StringComparison.OrdinalIgnoreCase));
    }

    private async Task ConsultarDuasPaginasAsync(HttpClient cliente)
    {
        using HttpRequestMessage pedido = ClienteDoRascunhoDeTeste.Requisicao(_conta, HttpMethod.Get, Rota + "?limit=1");
        using HttpResponseMessage primeira = await cliente.SendAsync(pedido);
        string proximo = LinkDePaginacao.Proximo(primeira)!;
        using HttpRequestMessage continuacao = ClienteDoRascunhoDeTeste.Requisicao(_conta, HttpMethod.Get, proximo.StartsWith('/') ? proximo : new Uri(proximo).PathAndQuery);
        using HttpResponseMessage segunda = await cliente.SendAsync(continuacao);
        segunda.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private sealed class CapturadorDeConsultas : DbCommandInterceptor
    {
        public List<string> Comandos { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(command);
            if (command.CommandText.Contains("rascunhos_processos_seletivos", StringComparison.OrdinalIgnoreCase))
            {
                Comandos.Add(command.CommandText);
            }

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private async Task RevogarAsync(Guid concessao)
    {
        string gestor = $"conta.gestor.{Guid.NewGuid():N}";
        await ConcessoesDeTeste.ConcederGovernancaAsync(fixture.Factory.Services, gestor, TipoDeGovernanca.GestorDeAcessos);
        using HttpClient cliente = _apoio.Cliente(gestor);
        cliente.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpResponseMessage resposta = await cliente.PostAsJsonAsync(
            new Uri($"/api/autorizacao/concessoes/{concessao}/revogacao", UriKind.Relative),
            new { motivo = "Mudou de função na unidade.", confirmacaoEmail = ConcessoesDeTeste.EmailDeTeste });
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private async Task<HttpResponseMessage> ListarAsync(string consulta = "")
    {
        using HttpClient cliente = _apoio.Cliente(_conta);
        return await cliente.GetAsync(new Uri(Rota + consulta, UriKind.Relative));
    }

    private static async Task<JsonElement[]> ItensAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return [.. (await ClienteDoRascunhoDeTeste.Corpo(resposta)).EnumerateArray()];
    }

    private async Task<Guid> SemearAsync(Guid unidade)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        RascunhoDeProcessoSeletivo rascunho = RascunhoDeProcessoSeletivo.Criar(unidade,
            DocumentoDoRascunho.Criar("{}", null).Value!).Value!;
        _rascunhos.Add(rascunho.Id);
        banco.RascunhosDeProcessosSeletivos.Add(rascunho);
        await banco.SaveChangesAsync();
        return rascunho.Id;
    }
}

internal static class DescarteDosRascunhosDaListagem
{
    internal static async Task RemoverAsync(UniPlusDbContext banco, IQueryable<RascunhoDeProcessoSeletivo> consulta)
    {
        Guid[] ids = await consulta.Select(r => r.Id).ToArrayAsync();
        foreach (Guid id in ids)
        {
            (await new ExclusaoDoRascunhoDeTeste(banco).ExcluirNaTransacaoAsync(id)).Resposta.IsSuccess.Should().BeTrue();
        }
    }
}
