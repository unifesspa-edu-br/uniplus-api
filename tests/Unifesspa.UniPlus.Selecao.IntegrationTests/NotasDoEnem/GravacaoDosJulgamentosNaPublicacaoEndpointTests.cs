namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
public sealed class GravacaoDosJulgamentosNaPublicacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "A publicação e a correção do definitivo sem recursos não gravam julgamentos")]
    public async Task Publicar_SemRecursos_NaoGravaJulgamentos()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        using HttpClient cliente = host.CreateClient();
        await CalcularAsync(host, cenario);
        await PublicarAsync(cliente, cenario, HostComCalculoDeTeste.Resultado.Id);
        (await JulgamentosAsync(cenario)).Should().BeEmpty();
        await CalcularAsync(host, cenario, HostComCalculoDeTeste.Definitivo.Id);
        Guid definitivo = await PublicarAsync(cliente, cenario, HostComCalculoDeTeste.Definitivo.Id);
        (await JulgamentosAsync(cenario)).Should().BeEmpty();
        await PublicarAsync(cliente, cenario, HostComCalculoDeTeste.Definitivo.Id, definitivo);
        (await JulgamentosAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O definitivo publica o julgamento do recurso e a correção preserva a publicação")]
    public async Task Publicar_ComRecursoDecidido_GravaJulgamentoUmaVez()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        using HttpClient cliente = host.CreateClient();
        Guid preliminar = await PublicarPreliminarAsync(host, cliente, cenario);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        CenarioDoJulgamentoEmCurso recurso = await PrepararRecursoAsync(escopo.ServiceProvider, cenario, preliminar);
        Guid julgamento = await recurso.AbrirEDecidirAsync();
        (await JulgamentosAsync(cenario)).Should().BeEmpty();
        (await DecisoesAsync(recurso)).Should().BeEmpty();
        await PublicarEConferirCorrecaoAsync(host, cliente, cenario, recurso, julgamento);
    }

    private async Task PublicarEConferirCorrecaoAsync(WebApplicationFactory<HostAssemblyMarker> host, HttpClient cliente,
        Cenario cenario, CenarioDoJulgamentoEmCurso recurso, Guid julgamento)
    {
        await CalcularAsync(host, cenario, HostComCalculoDeTeste.Definitivo.Id);
        Guid definitivo = await PublicarAsync(cliente, cenario, HostComCalculoDeTeste.Definitivo.Id);
        DateTimeOffset publicadaEm = await DataDoAtoAsync(definitivo);
        await ConferirPublicacaoAsync(cenario, recurso, julgamento, definitivo, publicadaEm);
        await PublicarAsync(cliente, cenario, HostComCalculoDeTeste.Definitivo.Id, definitivo);
        await ConferirPublicacaoAsync(cenario, recurso, julgamento, definitivo, publicadaEm);
    }

    [Fact(DisplayName = "Cada pessoa lê sua decisão depois da publicação do definitivo")]
    public async Task Publicar_ComDoisRecursosDecididos_MostraCadaDecisaoADona()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await using WebApplicationFactory<HostAssemblyMarker> leitura = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, ajustar: ComRecurso);
        using HttpClient cliente = host.CreateClient();
        using HttpClient clienteDeLeitura = leitura.CreateClient();
        Guid preliminar = await PublicarPreliminarAsync(host, cliente, cenario);
        PrazoDeRecurso prazo = await PrepararDecisoesAsync(cenario, preliminar);
        await ConferirSemDecisaoAsync(clienteDeLeitura, cenario, prazo.Id);
        DateTimeOffset publicadaEm = await PublicarDefinitivoAsync(host, cliente, cenario);
        await ConferirDecisaoAsync(clienteDeLeitura, cenario, prazo.Id, 0, "DEFERIDO", publicadaEm);
        await ConferirDecisaoAsync(clienteDeLeitura, cenario, prazo.Id, 1, "INDEFERIDO", publicadaEm);
        (await JulgamentosAsync(cenario)).Should().HaveCount(2);
    }

    private static ConfiguracaoPublicada ComRecurso(ConfiguracaoPublicada publicada)
    {
        FaseCronograma fase = FaseComRecurso();
        CronogramaDeclarado cronograma = new(publicada.Cronograma.Localidade, publicada.Cronograma.AlgoritmoContagemPrazo,
            [.. publicada.Cronograma.CronogramaFases.Select(item => item.Id == fase.Id ? fase : item)]);
        FormularioProcesso formulario = FormularioProcesso.Criar(
            new FormularioDeclarado(CodigoDoFormulario.Criar("RECURSO_CLASSIFICACAO").Value!, fase.Id, false),
            CronogramaDoProcesso.Do(cronograma.CronogramaFases), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Value!;
        ColetaDeclarada coleta = publicada.Coleta;
        return new(cronograma, publicada.Avaliacao, publicada.Vagas, publicada.Exigencias,
            new ColetaDeclarada(coleta.Campos, coleta.GruposColetados, [.. coleta.Formularios, formulario], coleta.TermosExigidos,
                coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados), publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel)
        { DatasDeReferenciaDosDados = publicada.DatasDeReferenciaDosDados, DonosDosDadosCalculados = publicada.DonosDosDadosCalculados };
    }

    private static FaseCronograma FaseComRecurso()
    {
        FaseCronograma fase = FaseDoResultadoDeTeste.Fase;
        ProcedimentosDeRecurso procedimentos = ProcedimentosDeRecurso.De([ProcedimentoDeRecursoDeclarado.De(
            TipoMotivoDeDecisao.Classificacao, null, ReferenciaRegra.De(RegraDeProcedimentoDoRecurso.Recorrecao.Codigo(), "v1", new string('a', 64)))]);
        RegraRecursoFase regra = RegraRecursoFase.Criar(
            ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('d', 64)),
            ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = "RECURSO_CLASSIFICACAO" },
            HostComCalculoDeTeste.Resultado.Id, procedimentos).Value!;
        return FaseCronograma.Reidratar(fase.Chave, fase.Id,
            new OrigemDoTipoDeFase(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio,
                fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao, fase.OrganizadaEmChamadas)
            { Nome = fase.TipoFaseNome },
            new DecisoesDeCronogramaDaFase(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel),
            new PublicacoesDaFase([.. fase.Produtos], regra, ["CLASSIFICACAO"], null), [.. fase.BancasRequeridas], null);
    }

    private async Task<PrazoDeRecurso> PrepararDecisoesAsync(Cenario cenario, Guid preliminar)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        PrazoDeRecurso prazo = await GravarPrazoAsync(db, cenario.Processo.ProcessoId, preliminar);
        Guid banca = (await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(servicos, cenario.Processo.ProcessoId)).Vinculos.BancaId;
        await GravarDecisaoAsync(servicos, cenario, prazo, banca, 0, SentidoDoMotivo.Favoravel);
        await GravarDecisaoAsync(servicos, cenario, prazo, banca, 1, SentidoDoMotivo.Desfavoravel);
        return prazo;
    }

    // A decisão, deferida ou indeferida, é gravada direto no banco: aqui se confere a publicação e a leitura, não o julgamento.
    private static async Task GravarDecisaoAsync(IServiceProvider servicos, Cenario cenario, PrazoDeRecurso prazo,
        Guid banca, int pessoa, SentidoDoMotivo sentido)
    {
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = cenario.Inscricoes[pessoa];
        string numero = (await db.Inscricoes.AsNoTracking().SingleAsync(i => i.Id == inscricao)).NumeroInscricao!;
        Guid comprovante = await db.ComprovantesInscricao.Where(c => c.InscricaoId == inscricao).Select(c => c.Id).SingleAsync();
        DecisaoContestada contestada = DecisaoContestada.Criar(
            LugarDaDecisao.DaFase(FaseDoResultadoDeTeste.Fase.Id), TipoMotivoDeDecisao.Classificacao, alvo: null, chamadaId: null);
        RecursoApresentado apresentado = RecursoApresentado.Criar(prazo, new(inscricao, numero, comprovante),
            CenarioDoRecursoGravado.Envio(CenarioDoRecursoGravado.Texto, contestada), prazo.InicioDaAdmissao);
        await new RecursosApresentadosRepository(db, servicos.GetRequiredService<IUniPlusEncryptionService>(),
            servicos.GetRequiredService<IUniPlusBlindIndexService>()).AdicionarAsync(apresentado);
        await db.SaveChangesAsync();
        await DecisaoLegivelDeTeste.GravarAsync(servicos, apresentado, banca, prazo.VersaoConfiguracaoId, prazo.FimExclusivo, sentido);
    }

    private static async Task ConferirSemDecisaoAsync(HttpClient cliente, Cenario cenario, Guid prazo)
    {
        foreach (int pessoa in new[] { 0, 1 })
        {
            JsonElement recurso = await ObterRecursoAsync(cliente, cenario, prazo, pessoa);
            recurso.GetProperty("respostas").GetProperty("JUSTIFICATIVA").GetString().Should().Be(CenarioDoRecursoGravado.Texto);
            recurso.GetProperty("decisoesPublicadas").GetArrayLength().Should().Be(0);
        }
    }

    private static async Task ConferirDecisaoAsync(HttpClient cliente, Cenario cenario, Guid prazo, int pessoa, string resultado, DateTimeOffset data)
    {
        JsonElement decisoes = (await ObterRecursoAsync(cliente, cenario, prazo, pessoa)).GetProperty("decisoesPublicadas");
        decisoes.GetArrayLength().Should().Be(1);
        decisoes[0].GetProperty("resultado").GetProperty("codigo").GetString().Should().Be(resultado);
        decisoes[0].GetProperty("publicadaEm").GetDateTimeOffset().Should().Be(data);
    }

    private static async Task<JsonElement> ObterRecursoAsync(HttpClient cliente, Cenario cenario, Guid prazo, int pessoa)
    {
        string rota = $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/inscricao/recursos/{prazo}";
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, $"conta-{cenario.Inscricoes[pessoa]:N}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, Pessoas[pessoa].Cpf);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.IssuerHeader, "https://issuer");
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.recurso.v1+json");
        return await CorpoAsync(await cliente.SendAsync(pedido), HttpStatusCode.OK);
    }

    private async Task<Guid> PublicarPreliminarAsync(WebApplicationFactory<HostAssemblyMarker> host, HttpClient cliente, Cenario cenario)
    {
        await CalcularAsync(host, cenario);
        return await PublicarAsync(cliente, cenario, HostComCalculoDeTeste.Resultado.Id);
    }

    private async Task<DateTimeOffset> PublicarDefinitivoAsync(WebApplicationFactory<HostAssemblyMarker> host, HttpClient cliente, Cenario cenario)
    {
        await CalcularAsync(host, cenario, HostComCalculoDeTeste.Definitivo.Id);
        Guid definitivo = await PublicarAsync(cliente, cenario, HostComCalculoDeTeste.Definitivo.Id);
        return await DataDoAtoAsync(definitivo);
    }

    // O cenário devolvido cria contextos com as opções deste escopo: quem chama o mantém aberto enquanto o usa.
    private static async Task<CenarioDoJulgamentoEmCurso> PrepararRecursoAsync(IServiceProvider servicos, Cenario cenario, Guid preliminar)
    {
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        PrazoDeRecurso prazo = await GravarPrazoAsync(db, cenario.Processo.ProcessoId, preliminar);
        Guid inscricaoId = cenario.Inscricoes.Values.First();
        string numero = (await db.Inscricoes.AsNoTracking().SingleAsync(i => i.Id == inscricaoId)).NumeroInscricao!;
        Guid comprovante = await db.ComprovantesInscricao.Where(c => c.InscricaoId == inscricaoId).Select(c => c.Id).SingleAsync();
        DbContextOptions<MonolitoDbContext> opcoes = servicos.GetRequiredService<DbContextOptions<MonolitoDbContext>>();
        return await CenarioDoJulgamentoEmCurso.CriarAsync(() => new MonolitoDbContext(opcoes),
            servicos.GetRequiredService<IUniPlusEncryptionService>(), servicos.GetRequiredService<IUniPlusBlindIndexService>(),
            prazo, new(inscricaoId, numero, comprovante), FaseDoResultadoDeTeste.Fase.Id);
    }

    internal static async Task<PrazoDeRecurso> GravarPrazoAsync(UniPlusDbContext db, Guid processo, Guid preliminar)
    {
        AtoDoProcesso ato = await db.AtosDoProcesso.AsNoTracking().SingleAsync(a => a.Id == preliminar);
        Guid versao = await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processo).Select(v => v.Id).FirstAsync();
        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(ato, versao, new(ato.PublicadoEm, ato.PublicadoEm, ato.PublicadoEm.AddTicks(20)));
        db.PrazosDeRecurso.Add(prazo);
        await db.SaveChangesAsync();
        return prazo;
    }

    private async Task ConferirPublicacaoAsync(Cenario cenario, CenarioDoJulgamentoEmCurso recurso, Guid julgamento, Guid ato, DateTimeOffset data)
    {
        JulgamentoDoDefinitivo linha = (await JulgamentosAsync(cenario)).Should().ContainSingle().Subject;
        linha.AtoId.Should().Be(ato);
        linha.JulgamentoId.Should().Be(julgamento);
        linha.InscricaoId.Should().Be(recurso.Apresentado.InscricaoId);
        linha.ChamadaId.Should().BeNull();
        DecisaoPublicadaDoRecurso decisao = (await DecisoesAsync(recurso)).Should().ContainSingle().Subject;
        decisao.JulgamentoId.Should().Be(julgamento);
        decisao.PublicadaEm.Should().Be(data);
    }

    private Task<DateTimeOffset> DataDoAtoAsync(Guid ato) => _apoio.NoBancoAsync(db =>
        db.AtosDoProcesso.Where(a => a.Id == ato).Select(a => a.PublicadoEm).SingleAsync());

    private Task<IReadOnlyList<DecisaoPublicadaDoRecurso>> DecisoesAsync(CenarioDoJulgamentoEmCurso recurso) => _apoio.NoBancoAsync(async db =>
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await new JulgamentosDoDefinitivoRepository(db, escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(),
            escopo.ServiceProvider.GetRequiredService<IUniPlusBlindIndexService>())
            .ListarDecisoesPublicadasAsync(recurso.Apresentado.Id, [recurso.Apresentado.Decisoes[0].Id]);
    });

    private static async Task CalcularAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid? item = null) =>
        _ = await CorpoAsync(await PedirAsync(host, cenario, item: item), HttpStatusCode.Created);

    private async Task<Guid> PublicarAsync(HttpClient cliente, Cenario cenario, Guid item, Guid? corrigido = null)
    {
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
            fixture.Factory, cenario.Processo.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");
        PublicarProdutoDoEditalEndpointTests.OpcoesDaPublicacao? opcoes = corrigido is null ? null : new(
            AtoCorrigidoId: corrigido, Motivo: "Ajuste no definitivo");
        HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            cliente, cenario.Processo.ProcessoId, item, documento, opcoes);
        return (await CorpoAsync(resposta, HttpStatusCode.Created)).GetProperty("atoId").GetGuid();
    }

    private Task<List<JulgamentoDoDefinitivo>> JulgamentosAsync(Cenario cenario) => _apoio.NoBancoAsync(db =>
        db.Set<JulgamentoDoDefinitivo>().AsNoTracking().Where(j => j.ProcessoSeletivoId == cenario.Processo.ProcessoId).ToListAsync());
}
