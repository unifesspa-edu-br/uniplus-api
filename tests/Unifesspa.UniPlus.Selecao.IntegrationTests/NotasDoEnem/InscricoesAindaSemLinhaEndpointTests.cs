namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;
using Outbox.Cascading.AcessoAosDadosDoProcesso;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class InscricoesAindaSemLinhaEndpointTests(CascadingFixture fixture)
{
    private readonly ApoioDaImportacaoDeNotasDeTeste _apoio = new(fixture);

    [Fact]
    public async Task Listar_SemImportacao_RetornaSomenteInscricoesEnviadas()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1, 2);
        await MarcarComoRascunhoAsync(cenario.Inscricoes[2]);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await ConsultarAsync(cliente, cenario.RotaDasInscricoesAindaSemLinha);

        (await InscricoesAsync(resposta)).Should().BeEquivalentTo([cenario.Inscricoes[0], cenario.Inscricoes[1]]);
    }

    [Fact]
    public async Task Listar_AposImportacaoParcial_RetornaRestantesETotalSomenteQuandoPedido()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1, 2);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, Arquivo(0));
        importacao.StatusCode.Should().Be(HttpStatusCode.Created);
        using HttpResponseMessage comTotal = await ConsultarAsync(cliente, cenario.RotaDasInscricoesAindaSemLinha + "?include_total=true");
        using HttpResponseMessage semTotal = await ConsultarAsync(cliente, cenario.RotaDasInscricoesAindaSemLinha);

        (await InscricoesAsync(comTotal)).Should().BeEquivalentTo([cenario.Inscricoes[1], cenario.Inscricoes[2]]);
        comTotal.Headers.GetValues("X-Total-Count").Should().Equal("2");
        semTotal.Headers.Contains("X-Total-Count").Should().BeFalse();
    }

    [Fact]
    public async Task Listar_LinhasEmConflito_ContaInscritoComoPresente()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario,
            Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]));
        importacao.StatusCode.Should().Be(HttpStatusCode.Created);
        using HttpResponseMessage resposta = await ConsultarAsync(cliente, cenario.RotaDasInscricoesAindaSemLinha);

        (await InscricoesAsync(resposta)).Should().Equal(cenario.Inscricoes[1]);
    }

    [Fact]
    public async Task Listar_SemPendentes_RetornaListaVaziaETotalZero()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, Arquivo(0));
        importacao.StatusCode.Should().Be(HttpStatusCode.Created);
        using HttpResponseMessage resposta = await ConsultarAsync(cliente, cenario.RotaDasInscricoesAindaSemLinha + "?include_total=true");

        (await InscricoesAsync(resposta)).Should().BeEmpty();
        resposta.Headers.GetValues("X-Total-Count").Should().Equal("0");
    }

    [Fact]
    public async Task Listar_ComLimiteUm_PercorreTodosNosDoisSentidosSemRepeticao()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1, 2, 3);
        using HttpClient cliente = fixture.Factory.CreateClient();
        (List<Guid> ida, string? anterior) = await PercorrerAsync(cliente, cenario.RotaDasInscricoesAindaSemLinha + "?limit=1", true, cenario.Inscricoes.Count);
        ida.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(cenario.Inscricoes.Values);
        (List<Guid> volta, _) = await PercorrerAsync(cliente, anterior, false, cenario.Inscricoes.Count);
        volta.Should().Equal(ida.AsEnumerable().Reverse().Skip(1));
    }

    [Fact]
    public async Task Listar_PendentesImportadosEntrePaginas_NaoOfereceLinksParaPaginasVazias()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage primeira = await ConsultarAsync(cliente, cenario.RotaDasInscricoesAindaSemLinha + "?limit=1");
        Guid primeiroId = (await InscricoesAsync(primeira)).Should().ContainSingle().Which;
        string cursor = LinkDePaginacao.Proximo(primeira)!;
        cursor.Should().NotBeNullOrEmpty();
        int primeiroIndice = cenario.Inscricoes.Single(par => par.Value == primeiroId).Key;
        int ultimoIndice = cenario.Inscricoes.Keys.Single(indice => indice != primeiroIndice);
        await ImportarIndiceAsync(cliente, cenario, primeiroIndice);
        await ConferirPaginaAsync(cliente, cursor, [cenario.Inscricoes[ultimoIndice]]);
        await ImportarIndiceAsync(cliente, cenario, ultimoIndice);
        await ConferirPaginaAsync(cliente, cursor, []);
    }

    private static async Task ConferirPaginaAsync(HttpClient cliente, string cursor, Guid[] esperados)
    {
        using HttpResponseMessage resposta = await ConsultarAsync(cliente, cursor);
        (await InscricoesAsync(resposta)).Should().Equal(esperados);
        LinkDePaginacao.Anterior(resposta).Should().BeNull();
        LinkDePaginacao.Proximo(resposta).Should().BeNull();
    }

    private static async Task ImportarIndiceAsync(HttpClient cliente, Cenario cenario, int indice)
    {
        using HttpResponseMessage resposta = await ImportarAsync(cliente, cenario, Arquivo(indice));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    private static async Task<(List<Guid>, string?)> PercorrerAsync(HttpClient cliente, string? endereco, bool avancar, int limite)
    {
        List<Guid> itens = [];
        string? anterior = null;
        while (endereco is not null && itens.Count <= limite)
        {
            using HttpResponseMessage resposta = await ConsultarAsync(cliente, endereco);
            Guid[] pagina = await InscricoesAsync(resposta);
            pagina.Should().ContainSingle();
            itens.AddRange(pagina);
            anterior = LinkDePaginacao.Anterior(resposta);
            endereco = avancar ? LinkDePaginacao.Proximo(resposta) : anterior;
        }
        endereco.Should().BeNull();
        return (itens, anterior);
    }

    [Fact]
    public async Task Listar_SemPermissao_RecusaAConsulta()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, cenario.RotaDasInscricoesAindaSemLinha);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "diogo.souza");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Listar_EtapaDeOutroProcesso_RecusaEscopo()
    {
        Cenario primeiro = await _apoio.NovoCenarioAsync(0);
        Cenario outro = await _apoio.NovoCenarioAsync(1);
        using HttpClient cliente = fixture.Factory.CreateClient();
        string rota = primeiro.RotaDasInscricoesAindaSemLinha.Replace(primeiro.Processo.EtapaDoEnemId.ToString(), outro.Processo.EtapaDoEnemId.ToString(), StringComparison.Ordinal);
        using HttpResponseMessage resposta = await ConsultarAsync(cliente, rota);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
    }

    [Fact]
    public async Task Listar_InscritoPendente_NaoExpoeCpfCompletoNemNotaEImpedeCache()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        string pessoa = $"consulta.enem.{Guid.NewGuid():N}";
        await ConcederPermissoesAsync(cenario, pessoa, true, true);
        using HttpRequestMessage pedido = RequisicaoDaPessoa(cenario.RotaDasInscricoesAindaSemLinha, pessoa);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await CorpoComSucessoAsync(resposta);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        JsonElement inscrito = documento.RootElement.EnumerateArray().Single();

        inscrito.GetProperty("cpf").GetProperty("valor").GetString().Should().Be(PessoaDaBancaDeTeste.CpfMascarado(Pessoas[0]));
        corpo.Should().NotContain(Pessoas[0].Cpf);
        inscrito.TryGetProperty("nota", out _).Should().BeFalse();
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Listar_SemPermissaoDaClasse_OmiteCampo(bool pessoal, bool identificador)
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        string pessoa = $"consulta.enem.{Guid.NewGuid():N}";
        await ConcederPermissoesAsync(cenario, pessoa, pessoal, identificador);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = RequisicaoDaPessoa(cenario.RotaDasInscricoesAindaSemLinha, pessoa);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        await ConferirProjecaoAsync(resposta, cenario, identificador);
    }

    [Fact]
    public async Task Listar_RegistroDeInscricaoNaoGravado_NaoEntregaAPagina()
    {
        (Cenario cenario, string pessoa) = await CenarioComPermissoesAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(static services => services.RecusarRegistroDeInscricao());

        using HttpResponseMessage resposta = await ListarAsync(host, cenario, pessoa);

        await ConferirSemInscricaoAsync(resposta, HttpStatusCode.ServiceUnavailable, cenario);
    }

    [Fact]
    public async Task Listar_PermissaoRetiradaDepoisDoFiltro_RecusaERegistra()
    {
        (Cenario cenario, string pessoa) = await CenarioComPermissoesAsync();
        LeiturasDasConcessoes? leituras = null;
        await using WebApplicationFactory<HostAssemblyMarker> host = ComServicos(services => leituras = services.RetirarConcessoesDepoisDaPrimeiraLeitura());

        using HttpResponseMessage resposta = await ListarAsync(host, cenario, pessoa);

        await ConferirSemInscricaoAsync(resposta, HttpStatusCode.NotFound, cenario);
        leituras!.Total.Should().BeGreaterThan(1, "o filtro da banca permitiu, e a recusa é da decisão que a consulta exerce");
        host.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.AtorContaId == pessoa && !r.Permitido && r.Permissao == PermissaoSelecao.LotesDoRetornoDoInepConsultar.Codigo)
            .Should().ContainSingle();
    }

    private async Task<(Cenario Cenario, string Pessoa)> CenarioComPermissoesAsync()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        string pessoa = $"consulta.enem.{Guid.NewGuid():N}";
        await ConcederPermissoesAsync(cenario, pessoa, true, true);
        return (cenario, pessoa);
    }

    private WebApplicationFactory<HostAssemblyMarker> ComServicos(Action<IServiceCollection> trocar) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(trocar));

    private static async Task<HttpResponseMessage> ListarAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, string pessoa)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = RequisicaoDaPessoa(cenario.RotaDasInscricoesAindaSemLinha, pessoa);
        return await cliente.SendAsync(pedido);
    }

    private static async Task ConferirSemInscricaoAsync(HttpResponseMessage resposta, HttpStatusCode esperado, Cenario cenario)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(esperado, corpo);
        corpo.Should().NotContain(cenario.Inscricoes[0].ToString()).And.NotContain(Pessoas[0].Nome)
            .And.NotContain(Pessoas[0].Cpf).And.NotContain(PessoaDaBancaDeTeste.CpfMascarado(Pessoas[0]));
    }

    private async Task ConcederPermissoesAsync(Cenario cenario, string pessoa, bool pessoal, bool identificador)
    {
        List<string> permissoes = [PermissaoSelecao.LotesDoRetornoDoInepConsultar.Codigo,
            PermissaoSelecao.DadosPublicosConsultar.Codigo, PermissaoSelecao.DadosInternosConsultar.Codigo];
        if (pessoal) permissoes.Add(PermissaoSelecao.DadosPessoaisConsultar.Codigo);
        if (identificador) permissoes.Add(PermissaoSelecao.DadosIdentificadoresConsultar.Codigo);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [.. permissoes]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, pessoa, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        await DesignarAsync(fixture, cenario.Processo.ProcessoId, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, pessoa), FuncaoNaBanca.Integrante);
    }

    private static async Task<string> CorpoComSucessoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return corpo;
    }

    private static HttpRequestMessage RequisicaoDaPessoa(string caminho, string pessoa)
    {
        HttpRequestMessage pedido = Requisicao(HttpMethod.Get, caminho, papel: null);
        pedido.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, pessoa);
        return pedido;
    }

    private static async Task ConferirProjecaoAsync(HttpResponseMessage resposta, Cenario cenario, bool identificador)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        JsonElement inscrito = documento.RootElement.EnumerateArray().Single();
        ConferirIdentificadores(inscrito, identificador);
        inscrito.GetProperty("id").GetGuid().Should().Be(cenario.Inscricoes[0]);
        inscrito.TryGetProperty("numeroInscricao", out _).Should().BeTrue();
        inscrito.TryGetProperty("situacao", out _).Should().BeTrue();
        inscrito.TryGetProperty("ofertas", out _).Should().BeTrue();
        inscrito.TryGetProperty("nota", out _).Should().BeFalse();
        corpo.Should().NotContain(Pessoas[0].Cpf);
    }

    private static void ConferirIdentificadores(JsonElement inscrito, bool identificador)
    {
        inscrito.TryGetProperty("nome", out JsonElement nome).Should().Be(identificador);
        inscrito.TryGetProperty("cpf", out JsonElement cpf).Should().Be(identificador);
        if (identificador) nome.GetProperty("valor").GetString().Should().Be(Pessoas[0].Nome);
        if (identificador) cpf.GetProperty("valor").GetString().Should().Be(PessoaDaBancaDeTeste.CpfMascarado(Pessoas[0]));
    }

    private async Task MarcarComoRascunhoAsync(Guid inscricao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Inscricoes.Where(i => i.Id == inscricao)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Situacao, SituacaoInscricao.Rascunho));
    }

    private static async Task<HttpResponseMessage> ConsultarAsync(HttpClient cliente, string endereco)
    {
        string caminho = Uri.TryCreate(endereco, UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri.PathAndQuery : endereco;
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, caminho);
        return await cliente.SendAsync(pedido);
    }

    private static async Task<Guid[]> InscricoesAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        return [.. documento.RootElement.EnumerateArray().Select(i => i.GetProperty("id").GetGuid())];
    }
}
