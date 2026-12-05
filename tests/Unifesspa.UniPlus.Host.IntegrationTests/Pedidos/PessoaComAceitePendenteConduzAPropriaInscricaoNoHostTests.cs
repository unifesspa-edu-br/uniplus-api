namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class PessoaComAceitePendenteConduzAPropriaInscricaoNoHostTests : IAsyncLifetime, IAsyncDisposable
{
    private static readonly DateTimeOffset Inicio = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fim = new(2027, 2, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly PedidosDeConcessaoTestBase.Persona Candidata = new("candidata.inscricao", "Helena Bianca Sueli Rezende", "candidata.inscricao@uniplus-test.local");
    private readonly PostgreSqlContainer _banco = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase("uniplus").WithUsername("uniplus_test").WithPassword("uniplus_test").Build();
    private readonly AmbienteDoHostDoMonolito _ambiente = new();
    private MonolitoApiFactory _factory = null!;
    private WebApplicationFactory<HostAssemblyMarker> _host = null!;
    private Guid _processo;
    private Guid _concessao;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_banco.StartAsync(), _ambiente.IniciarAsync());
        _ambiente.Configurar(_banco.GetConnectionString());
        _factory = new MonolitoApiFactory(_banco.GetConnectionString(), wolverineEnabled: true);
        _host = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(CenarioDaRecusaAntesDaLeitura.Relogio))));
        _ = _host.Services;
        _processo = await CriarProcessoDivulgadoAsync();
        _concessao = await CenarioDaRecusaAntesDaLeitura.ConcederAsync(_host.Services, Candidata);
        await CenarioDaRecusaAntesDaLeitura.PublicarTermoAsync(_host.Services);
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
        await _factory.DisposeAsync();
        await _ambiente.DisposeAsync();
        await _banco.DisposeAsync();
    }

    ValueTask IAsyncDisposable.DisposeAsync() => new(DisposeAsync());

    [Fact(DisplayName = "Pessoa com aceite pendente consulta e salva a própria inscrição, mas não consulta concessão")]
    public async Task Inscricao_ComAceitePendente_PermiteConsultaESalvamentoMasRecusaAcaoProtegida()
    {
        using HttpClient candidata = CenarioDaRecusaAntesDaLeitura.Cliente(_host.CreateClient(), Candidata);
        candidata.DefaultRequestHeaders.Add(TestAuthHandler.CpfHeader, PersonasDeTeste.Candidatas[2].Cpf);
        string rota = $"/api/selecao/processos-seletivos/{_processo}/inscricao";
        await IniciarInscricaoAsync(candidata, rota);
        string etag = await ConsultarInscricaoAsync(candidata, rota);
        await SalvarRespostaAsync(candidata, rota, etag);
        using HttpResponseMessage protegida = await candidata.GetAsync($"/api/autorizacao/concessoes/{_concessao}");
        await CenarioDaRecusaAntesDaLeitura.ConferirRecusaAsync(protegida);
    }

    private static async Task IniciarInscricaoAsync(HttpClient cliente, string rota)
    {
        using HttpRequestMessage pedido = Pedido(HttpMethod.Post, rota);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<string> ConsultarInscricaoAsync(HttpClient cliente, string rota)
    {
        using HttpRequestMessage pedido = Pedido(HttpMethod.Get, rota);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        return corpo.GetProperty("eTag").GetString()!;
    }

    private static async Task SalvarRespostaAsync(HttpClient cliente, string rota, string etag)
    {
        using HttpRequestMessage pedido = Pedido(HttpMethod.Put, rota);
        pedido.Headers.TryAddWithoutValidation("If-Match", etag);
        pedido.Content = JsonContent.Create(new { respostas = new Dictionary<string, object> { ["DESEJA_NOME_SOCIAL"] = false } });
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("formulario").GetProperty("respostas").GetProperty("DESEJA_NOME_SOCIAL").GetBoolean().Should().BeFalse();
    }

    private static HttpRequestMessage Pedido(HttpMethod metodo, string rota)
    {
        HttpRequestMessage pedido = new(metodo, rota);
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.inscricao.v1+json"));
        return pedido;
    }

    private async Task<Guid> CriarProcessoDivulgadoAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = ProcessoParaRemocaoDeCadastro.Criar($"teste-{Guid.NewGuid():N}");
        ConfigurarProcesso(processo);
        processo.DefinirCronogramaFases([FormularioDeTeste.FaseDeInscricao(1, Inicio, Fim)], []).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        DeclaracoesObrigatoriasDeTeste.Declarar(processo);
        DadosEdital dados = DadosEdital.Criar("001/2027", Inicio, Fim, Guid.NewGuid()).Value!;
        VersaoConfiguracao versao = CriarVersao(processo, dados);
        banco.ProcessosSeletivos.Add(processo);
        banco.VersoesConfiguracao.Add(versao);
        banco.CertamesDivulgados.Add(Divulgacao(processo, versao, dados));
        await banco.SaveChangesAsync();
        return processo.Id;
    }

    private static void ConfigurarProcesso(ProcessoSeletivo processo)
    {
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [], []).Value!).IsSuccess.Should().BeTrue();
        processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(cobra: false, valor: null, fundamentosCodigos: null).Value!).IsSuccess.Should().BeTrue();
        ConfiguracaoClassificacao classificacao = ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = ReferenciaRegra.De(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), "v1", new string('b', 64)),
            RegraOrdemAlocacao = ReferenciaRegra.De(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "v1", new string('c', 64)),
        }).Value!;
        processo.DefinirClassificacao(classificacao).IsSuccess.Should().BeTrue();
        processo.DefinirDistribuicaoVagas([CriarOferta()], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
    }

    private static ConfiguracaoDistribuicaoVagas CriarOferta()
    {
        ModalidadeSelecionada modalidade = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla,
            ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with
        { RegraRemanejamento = null, BaseLegal = "Ato de teste" }, 40).Value!;
        return ConfiguracaoDistribuicaoVagas.Criar(Guid.NewGuid(), new DistribuicaoDeVagasDeclarada
        { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('d', 64)), Modalidades = [modalidade] },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
    }

    private static VersaoConfiguracao CriarVersao(ProcessoSeletivo processo, DadosEdital dados)
    {
        string hash = new('a', 64);
        var catalogo = new DadosDeCatalogoDaConfiguracaoPublicada(
            ValoresSelecionaveisCongelados: CatalogoDoConjuntoBasico.ComValoresCongelados(),
            TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado>(StringComparer.Ordinal)
            {
                ["INSCRICAO"] = new("INSCRICAO", "Inscrição", UnicoPorObjeto: false, EhResultado: true, CongelaConfiguracao: false),
            });
        SnapshotCanonico snapshot = new SnapshotPublicacaoCanonicalizer().Canonicalizar(new EntradaCanonicalizacao(
            processo, dados, hash, "America/Belem", null, null, catalogo));
        DocumentoCongelado documento = new(snapshot.Bytes, snapshot.SchemaVersion, snapshot.AlgoritmoHash, hash);
        return VersaoConfiguracao.Abrir(processo.Id, documento, Guid.NewGuid(), "executor-do-teste", Inicio);
    }

    private static CertameDivulgado Divulgacao(ProcessoSeletivo processo, VersaoConfiguracao versao, DadosEdital dados) =>
        CertameDivulgado.Criar(processo.Id, versao.NumeroVersao, versao.AtoCriadorId, new string('a', 64), "1",
            new FacetasDoCertameDivulgado(processo.Identidade.IdentificadorLegivel!.Value.Valor, processo.Identidade.Nome!, dados.Numero, [], Inicio, Fim),
            """{"nome":"documento"}""", Inicio);
}
