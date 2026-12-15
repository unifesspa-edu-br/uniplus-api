namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class PutDaCorrecaoEndpointTests(CascadingFixture fixture)
{
    private readonly FakeTimeProvider _relogio = new(CenarioDeInscricaoPublicada.DentroDoPeriodo.GetUtcNow());
    private const string Campo = "CAMPO_DO_COMPLEMENTO";
    private const string Alteracao = "alteracao pendente";
    private const string Original = "resposta enviada";

    [Fact]
    public async Task Put_EnviadaComCorrecaoDeArquivo_RecusaEPreservaRetirada()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComPrazosDiferentes();
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        await EnviarAsync(cliente, processo, inicio);
        Guid arquivo = await CriarCorrecaoDeArquivoAsync(host, processo.Id);
        _relogio.SetUtcNow(new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero));
        JsonElement enviada = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        using HttpResponseMessage resposta = await CorrigirAsync(cliente, processo, enviada);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        await ConferirRetiradaAsync(host, inicio.GetProperty("id").GetGuid(), arquivo);
    }

    private static ProcessoSeletivo ProcessoComPrazosDiferentes()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosObrigatorios(nameof(Put_EnviadaComCorrecaoDeArquivo_RecusaEPreservaRetirada), ("COMPLEMENTO_DA_INSCRICAO", Campo));
        FaseCronograma fase = FaseComplementar();
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, fase], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirFormularioSemConjuntoBasico("COMPLEMENTO_DA_INSCRICAO", fase.Id, obrigatorio: true);
        processo.FormularioDoCodigo("INSCRICAO")!.DeclararPrazoDeEnvio(new JanelaDeTempo(null, new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero)));
        return processo;
    }

    private static FaseCronograma FaseComplementar() => FaseCronograma.Criar(ChaveLocal.Criar("fase_complementar").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: "COMPLEMENTAR", origemData: OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 2, 15, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;

    private static async Task ConferirRetiradaAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid inscricao, Guid arquivo)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        ICorrecaoPendenteRepository repositorio = escopo.ServiceProvider.GetRequiredService<ICorrecaoPendenteRepository>();
        (await repositorio.ObterDaInscricaoAsync(inscricao)).Todas.Should().ContainSingle(c => c.ArquivosRetirados.Contains(arquivo));
    }

    private static async Task<Guid> CriarCorrecaoDeArquivoAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid processoId)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        IConsultasDaInscricaoDoDono inscricoes = escopo.ServiceProvider.GetRequiredService<IConsultasDaInscricaoDoDono>();
        ICorrecaoPendenteRepository repositorio = escopo.ServiceProvider.GetRequiredService<ICorrecaoPendenteRepository>();
        DonoDaInscricao dono = (await inscricoes.ObterDonoDaAtivaPorProcessoECpfAsync(processoId, PersonasDeTeste.FernandaDrumond))!;
        Inscricao inscricao = (await inscricoes.ObterPorIdECpfEContaAsync(dono.InscricaoId, PersonasDeTeste.FernandaDrumond, dono.ContaId))!;
        inscricao.Formulario.Preenchimento.Respostas["NATURALIDADE_MUNICIPIO"].ValueKind.Should().Be(JsonValueKind.Object);
        CorrecoesDaInscricao correcoes = await repositorio.ObterDaInscricaoAsync(inscricao.Id);
        string codigo = inscricao.Formulario.FormulariosDasRespostas.FormularioDoDado("NATURALIDADE_MUNICIPIO")!;
        Guid arquivo = Guid.NewGuid();
        correcoes.MarcarRetirada(codigo, arquivo, inscricao.Formulario);
        await repositorio.GravarAsync(correcoes);
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return arquivo;
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost() => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(_relogio));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(CenarioDeInscricaoPublicada.GeoQueConfirma()));
        }));

    private async Task PublicarAsync(ProcessoSeletivo processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo, relogio: CenarioDeInscricaoPublicada.DentroDoPeriodo);
    }

    private static async Task EnviarAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement inicio)
    {
        Dictionary<string, JsonElement> respostas = new() { [Campo] = JsonSerializer.SerializeToElement(Original) };
        object corpo = CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, respostas);
        using HttpResponseMessage envio = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao/envio", "recibo-da-inscricao", corpo, inicio.GetProperty("eTag").GetString(), null);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> CorrigirAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement enviada) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Put, $"/api/selecao/processos-seletivos/{processo.Id}/inscricao",
            "inscricao", CenarioDeInscricaoPublicada.PedidoDeEnvio(processo,
                new Dictionary<string, JsonElement> { [Campo] = JsonSerializer.SerializeToElement(Alteracao) }),
            enviada.GetProperty("eTag").GetString(), null);

}
