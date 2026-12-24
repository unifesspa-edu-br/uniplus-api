namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A lista dos resultados preliminares por chamada no host real: quem não publica em nenhuma fase recebe o mesmo 404 do processo que não
/// existe, e quem publica só vê as chamadas que existem.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ResultadosPreliminaresEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string PublicaNoCga = "conta-que-publica-no-cga";
    private const string PublicaSoNaDona = "conta-que-publica-so-na-dona";
    private const string NaoEncontrado = "uniplus.selecao.resultado_da_chamada.nao_encontrado";

    private ProcessoSeletivo _processo = null!;

    public async Task InitializeAsync()
    {
        _processo = await NoBancoAsync(db => ProcessoComResultadoConsolidadoDeTeste.PublicarAsync(db, $"Resultados por chamada {Guid.CreateVersion7()}"));
        await ConcederAsync(PublicaNoCga, UnidadesDeTeste.Cga.OrigemId);
        await ConcederAsync(PublicaSoNaDona, _processo.UnidadeAdministradoraOrigemId);
    }

    public async Task DisposeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, PublicaNoCga);
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, PublicaSoNaDona);
    }

    [Fact(DisplayName = "Quem publica na unidade da fase recebe cada chamada com a fase, o resultado, o ciclo e a situação, sem cache")]
    public async Task Get_ComPermissaoNaFase_200()
    {
        Chamada chamada = await ChamarAsync(1);

        using HttpResponseMessage resposta = await ListarAsync(PublicaNoCga);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.resultados-preliminares-do-processo.v1+json");
        JsonElement item = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().Should().ContainSingle().Subject;
        item.EnumerateObject().Select(static campo => campo.Name).Should()
            .BeEquivalentTo("faseId", "faseNome", "chamadaId", "chamadaNumero", "ciclo", "produto", "situacao");
        ConferirItem(item, chamada);
    }

    [Fact(DisplayName = "Sem permissão na unidade da fase, a resposta é a mesma do processo que não existe")]
    public async Task Get_SemPermissaoNaFase_Mesmo404DoProcessoInexistente()
    {
        await ChamarAsync(1);

        using HttpResponseMessage semPermissao = await ListarAsync(PublicaSoNaDona);
        using HttpResponseMessage inexistente = await ListarAsync(PublicaNoCga, Guid.CreateVersion7());

        semPermissao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        semPermissao.Headers.CacheControl!.NoStore.Should().BeTrue();
        (string? Codigo, string? Titulo, string? Detalhe) recusa = await RecusaAsync(semPermissao);
        recusa.Codigo.Should().Be(NaoEncontrado);
        (await RecusaAsync(inexistente)).Should().Be(recusa);
    }

    [Fact(DisplayName = "A recusa entra uma só vez no registro de acesso, mesmo com mais de uma fase no processo")]
    public async Task Get_SemPermissao_UmSoRegistro()
    {
        using HttpResponseMessage resposta = await ListarAsync(PublicaSoNaDona);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        _processo.CronogramaFases.Should().HaveCountGreaterThan(1);
        RegistroDecisaoAcesso registro = fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.ProcessoId == _processo.Id).Should().ContainSingle().Subject;
        registro.Permitido.Should().BeFalse();
        registro.AtorContaId.Should().Be(PublicaSoNaDona);
        registro.Permissao.Should().Be(PermissaoSelecao.DocumentosDaFasePublicar.Codigo);
    }

    [Fact(DisplayName = "Quem publica na fase e está inscrito no processo recebe 403")]
    public async Task Get_InscritoNoProcesso_403()
    {
        await InscreverAsync(PublicaNoCga);

        using HttpResponseMessage resposta = await ListarAsync(PublicaNoCga);

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Sem autenticação, 401")]
    public async Task Get_SemToken_401()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await cliente.GetAsync(Rota(_processo.Id));

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "A chamada excluída não aparece na lista")]
    public async Task Get_ChamadaExcluida_ForaDaLista()
    {
        await ChamarAsync(1, excluida: true);
        Chamada segunda = await ChamarAsync(2);

        using HttpResponseMessage resposta = await ListarAsync(PublicaNoCga);

        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray()
            .Select(static item => item.GetProperty("chamadaId").GetGuid()).Should().Equal(segunda.Id);
    }

    [Fact(DisplayName = "Com o registro de acesso indisponível, a recusa responde 503")]
    public async Task Get_RegistroIndisponivel_503()
    {
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = fixture.Factory.WithWebHostBuilder(static builder =>
            builder.ConfigureServices(static servicos =>
                servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalha>())));
        using HttpClient cliente = comFalha.CreateClient();

        using HttpResponseMessage resposta = await ListarAsync(cliente, PublicaSoNaDona, _processo.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact(DisplayName = "O número de consultas ao banco é o mesmo com uma ou com quatro chamadas")]
    public async Task Get_MaisChamadas_MesmoNumeroDeConsultas()
    {
        ContadorDeConsultas contador = new();
        await using WebApplicationFactory<HostAssemblyMarker> comContador = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(contador))));
        using HttpClient cliente = comContador.CreateClient();
        await ChamarAsync(1);
        // O primeiro pedido prepara o que o host guarda em memória; só os seguintes se comparam.
        await ContarAsync(cliente, contador, chamadas: 1);
        int comUma = await ContarAsync(cliente, contador, chamadas: 1);
        await ChamarAsync(2);
        await ChamarAsync(3);
        await ChamarAsync(4);

        int comQuatro = await ContarAsync(cliente, contador, chamadas: 4);

        comUma.Should().BePositive();
        comQuatro.Should().Be(comUma);
    }

    private async Task<int> ContarAsync(HttpClient cliente, ContadorDeConsultas contador, int chamadas)
    {
        int antes = contador.Consultas;
        using HttpResponseMessage resposta = await ListarAsync(cliente, PublicaNoCga, _processo.Id);
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength().Should().Be(chamadas);
        return contador.Consultas - antes;
    }

    private void ConferirItem(JsonElement item, Chamada chamada)
    {
        FaseCronograma fase = _processo.CronogramaFases.Single(static f => f.OrganizadaEmChamadas);
        item.GetProperty("faseId").GetGuid().Should().Be(fase.Id);
        item.GetProperty("faseNome").GetString().Should().Be("Habilitação");
        item.GetProperty("chamadaId").GetGuid().Should().Be(chamada.Id);
        item.GetProperty("chamadaNumero").GetInt32().Should().Be(1);
        item.GetProperty("ciclo").GetInt32().Should().Be(1);
        JsonElement produto = item.GetProperty("produto");
        produto.GetProperty("produtoId").GetGuid().Should().Be(fase.Produtos.Single(static p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id);
        produto.GetProperty("nome").GetString().Should().Be($"Nome de {ProcessoComResultadoConsolidadoDeTeste.Ato}");
        item.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_AVALIACAO");
        item.GetProperty("situacao").GetProperty("rotulo").GetString().Should().Be("Em avaliação");
    }

    private static async Task<(string? Codigo, string? Titulo, string? Detalhe)> RecusaAsync(HttpResponseMessage resposta)
    {
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        return (corpo.GetProperty("code").GetString(), corpo.GetProperty("title").GetString(), corpo.GetProperty("detail").GetString());
    }

    private Task<Chamada> ChamarAsync(int numero, bool excluida = false) =>
        NoBancoAsync(db => ProcessoComResultadoConsolidadoDeTeste.ChamarAsync(db, _processo.Id, numero, excluida));

    private async Task<T> NoBancoAsync<T>(Func<UniPlusDbContext, Task<T>> acao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await acao(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>());
    }

    private Task<Guid> ConcederAsync(string conta, Guid unidade) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, conta, unidade, PermissaoSelecao.DocumentosDaFasePublicar.Codigo);

    private async Task InscreverAsync(string conta)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Guid versao = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().VersoesConfiguracao
            .Where(v => v.ProcessoSeletivoId == _processo.Id).Select(static v => v.Id).SingleAsync();
        await escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>().AdicionarAsync(Inscricao.Reidratar(
            Guid.CreateVersion7(), _processo.Id, TitularDaInscricao.Reidratar(PersonasDeTeste.KevinCarvalho, conta, TestAuthHandler.DefaultIssuer),
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, "000903", CancelamentoDaInscricao.Reidratar(null, null, null)),
            SoComOCpf(versao), 1, new DatasDeGravacaoDaInscricao(default, null)));
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
    }

    private static FormularioDaInscricao SoComOCpf(Guid versao) => FormularioDaInscricao.Reidratar(
        versao,
        PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.KevinCarvalho.Valor) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []),
        new Dictionary<string, JsonElement>(StringComparer.Ordinal),
        new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal)
        {
            ["CPF"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
        },
        FormulariosDoProcessoDeTeste.Produtores(["CPF"], []));

    private async Task<HttpResponseMessage> ListarAsync(string conta, Guid? processoId = null)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        return await ListarAsync(cliente, conta, processoId ?? _processo.Id);
    }

    private static async Task<HttpResponseMessage> ListarAsync(HttpClient cliente, string conta, Guid processoId)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, Rota(processoId));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private static Uri Rota(Guid processoId) => new($"/api/selecao/processos-seletivos/{processoId}/resultados-preliminares", UriKind.Relative);

    private sealed class RegistroQueFalha : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("tópico fora"));
    }
}
