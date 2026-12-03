namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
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
    public async Task Put_CorrecaoDeArquivoRelidaComMesmoMunicipio_NaoMarcaConteudoAlterado()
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
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        await ConferirRetiradaAsync(host, inicio.GetProperty("id").GetGuid(), arquivo);
    }

    private static ProcessoSeletivo ProcessoComPrazosDiferentes()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosObrigatorios(nameof(Put_CorrecaoDeArquivoRelidaComMesmoMunicipio_NaoMarcaConteudoAlterado), ("COMPLEMENTO_DA_INSCRICAO", Campo));
        FaseCronograma fase = FaseComplementar();
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, fase], []).IsSuccess.Should().BeTrue();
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

    [Fact]
    public async Task Put_EnviadaComDoisFormularios_PreservaEnvioECifraCorrecaoERecusaOutraAba()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComFormulariosObrigatorios(nameof(Put_EnviadaComDoisFormularios_PreservaEnvioECifraCorrecaoERecusaOutraAba),
            ("COMPLEMENTO_DA_INSCRICAO", Campo));
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        await EnviarAsync(cliente, processo, inicio);
        await CorrigirEConferirAsync(cliente, processo);
        await ConferirBancoAsync(processo.Id, inicio.GetProperty("id").GetGuid());
    }

    private static async Task CorrigirEConferirAsync(HttpClient cliente, ProcessoSeletivo processo)
    {
        JsonElement enviada = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        using HttpResponseMessage primeira = await CorrigirAsync(cliente, processo, enviada);
        using HttpResponseMessage segunda = await CorrigirAsync(cliente, processo, enviada);
        primeira.StatusCode.Should().Be(HttpStatusCode.OK, await primeira.Content.ReadAsStringAsync());
        segunda.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        JsonElement resposta = await primeira.Content.ReadFromJsonAsync<JsonElement>();
        resposta.GetProperty("formulario").GetProperty("respostas").GetProperty(Campo).GetString().Should().Be(Alteracao);
    }

    [Fact]
    public async Task Get_AposPutERepeticao_DevolveCorrecaoSemCriarOutra()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComFormulariosObrigatorios(nameof(Get_AposPutERepeticao_DevolveCorrecaoSemCriarOutra),
            ("COMPLEMENTO_DA_INSCRICAO", Campo));
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        await EnviarAsync(cliente, processo, inicio);
        await CorrigirELerNovamenteAsync(cliente, processo);
        await ConferirBancoAsync(processo.Id, inicio.GetProperty("id").GetGuid());
    }

    private static async Task CorrigirELerNovamenteAsync(HttpClient cliente, ProcessoSeletivo processo)
    {
        JsonElement enviada = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        using HttpResponseMessage primeira = await CorrigirAsync(cliente, processo, enviada);
        primeira.StatusCode.Should().Be(HttpStatusCode.OK, await primeira.Content.ReadAsStringAsync());
        JsonElement corrigida = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        corrigida.GetProperty("formulario").GetProperty("respostas").GetProperty(Campo).GetString().Should().Be(Alteracao);
        using HttpResponseMessage segunda = await CorrigirAsync(cliente, processo, corrigida);
        segunda.StatusCode.Should().Be(HttpStatusCode.OK, await segunda.Content.ReadAsStringAsync());
        JsonElement novamente = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        novamente.GetProperty("formulario").GetProperty("respostas").GetProperty(Campo).GetString().Should().Be(Alteracao);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Put_AcrescimoAusenteNoEnvio_PersisteDepoisDeOutroPut(bool grupo)
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComCampoOpcional();
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        await EnviarSemAcrescimosAsync(cliente, processo, inicio);
        JsonElement enviada = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        ConferirAcrescimo(await SalvarParteAsync(cliente, processo, enviada, PedidoDoAcrescimo(grupo)), grupo);
        JsonElement corrigida = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        ConferirAcrescimo(corrigida, grupo);
        await SalvarParteAsync(cliente, processo, corrigida, new InscricaoRequest(Respostas: new Dictionary<string, JsonElement> { ["RG_NUMERO"] = JsonSerializer.SerializeToElement("outro") }));
        ConferirAcrescimo(await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id), grupo);
    }

    private static ProcessoSeletivo ProcessoComCampoOpcional()
    {
        DadoColetado campo = DadoColetadoDeTeste.Coletando("APELIDO_TESTE", 1).ComRotulo("Apelido")
            .DeTexto("LIVRE").ComObrigatoriedade(Obrigatoriedade.Nunca).Construir();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Put_AcrescimoAusenteNoEnvio_PersisteDepoisDeOutroPut), camposAdicionais: [campo]);
        DefinirComposicaoFamiliarOpcional(processo, [campo]);
        return processo;
    }

    private static async Task EnviarSemAcrescimosAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement inicio)
    {
        InscricaoRequest pedido = CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, new Dictionary<string, JsonElement>()) with { Grupos = new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>() };
        using HttpResponseMessage envio = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao/envio", "recibo-da-inscricao", pedido, inicio.GetProperty("eTag").GetString(), null);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
    }

    private static InscricaoRequest PedidoDoAcrescimo(bool grupo) => grupo
        ? new InscricaoRequest(Grupos: new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>
        { ["COMPOSICAO_FAMILIAR"] = [Membro("membro-1", "ficticio", "Mãe"), Membro("membro-2", "outro", "Pai")] })
        : new InscricaoRequest(Respostas: new Dictionary<string, JsonElement> { ["APELIDO_TESTE"] = JsonSerializer.SerializeToElement("Teste") });

    private static OcorrenciaDeGrupoInscricaoInput Membro(string id, string rg, string parentesco) => new(id,
        new Dictionary<string, JsonElement>
        {
            ["RG_NUMERO_MEMBRO"] = JsonSerializer.SerializeToElement(rg),
            ["PARENTESCO_MEMBRO_FAMILIA"] = JsonSerializer.SerializeToElement(parentesco)
        });

    private static async Task<JsonElement> SalvarParteAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement anterior, InscricaoRequest pedido)
    {
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Put,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao", "inscricao", pedido, anterior.GetProperty("eTag").GetString(), null);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return await resposta.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static void ConferirAcrescimo(JsonElement inscricao, bool grupo)
    {
        JsonElement formulario = inscricao.GetProperty("formulario");
        if (grupo) ConferirMembros(formulario.GetProperty("grupos").GetProperty("COMPOSICAO_FAMILIAR"));
        else formulario.GetProperty("respostas").GetProperty("APELIDO_TESTE").GetString().Should().Be("Teste");
    }

    private static void ConferirMembros(JsonElement membros)
    {
        membros.GetArrayLength().Should().Be(2);
        ConferirMembro(membros[0], "membro-1", "ficticio", "Mãe");
        ConferirMembro(membros[1], "membro-2", "outro", "Pai");
    }

    private static void ConferirMembro(JsonElement membro, string id, string rg, string parentesco)
    {
        membro.GetProperty("id").GetString().Should().Be(id);
        JsonElement respostas = membro.GetProperty("respostas");
        respostas.GetProperty("RG_NUMERO_MEMBRO").GetString().Should().Be(rg);
        respostas.GetProperty("PARENTESCO_MEMBRO_FAMILIA").GetString().Should().Be(parentesco);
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

    private async Task ConferirBancoAsync(Guid processo, Guid inscricaoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IConsultasDaInscricaoDoDono inscricoes = escopo.ServiceProvider.GetRequiredService<IConsultasDaInscricaoDoDono>();
        DonoDaInscricao dono = (await inscricoes.ObterDonoDaAtivaPorProcessoECpfAsync(processo, PersonasDeTeste.FernandaDrumond))!;
        Inscricao inscricao = (await inscricoes.ObterPorIdECpfEContaAsync(dono.InscricaoId, PersonasDeTeste.FernandaDrumond, dono.ContaId))!;
        inscricao.Formulario.Preenchimento.Respostas[Campo].GetString().Should().Be(Original);
        List<CorrecaoPendenteRecord> correcoes = await db.Set<CorrecaoPendenteRecord>().AsNoTracking().Where(c => c.InscricaoId == inscricaoId).ToListAsync();
        correcoes.Should().ContainSingle();
        Encoding.UTF8.GetString(correcoes[0].ConteudoCifrado).Should().NotContain(Alteracao);
    }
}
