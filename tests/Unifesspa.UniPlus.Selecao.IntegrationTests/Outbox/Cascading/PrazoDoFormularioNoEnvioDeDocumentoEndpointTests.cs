namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.ColecaoInstantesEmResiduo.Name)]
public sealed class PrazoDoFormularioNoEnvioDeDocumentoEndpointTests(
    Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    [Fact]
    public async Task Publicar_FormularioObrigatorioComPrazoMenor_RecusaComCodigoProprio()
    {
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OpcoesDoProcessoSeletivoPublicavel opcoes = new()
        {
            Nome = $"Prazo obrigatório {Guid.CreateVersion7()}",
            Complementar = processo => EncurtarPrazo(processo),
        };
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, opcoes, fixture.Factory.Relogio);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, processo.Id, documento.Id, dataDoAto: new DateOnly(2026, 1, 1));
        await ConferirRecusaDaPublicacaoAsync(resposta);
    }

    private static async Task ConferirRecusaDaPublicacaoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("uniplus.selecao.formulario_processo.prazo_menor_que_inscricao");
    }

    private static void EncurtarPrazo(ProcessoSeletivo processo)
    {
        FormularioProcesso formulario = processo.Formularios.Single(f => f.Obrigatorio && f.FaseId == processo.CronogramaFases.Single(fase => fase.ColetaInscricao).Id);
        FaseCronograma fase = processo.CronogramaFases.Single(f => f.Id == formulario.FaseId);
        formulario.DeclararPrazoDeEnvio(new JanelaDeTempo(fase.Inicio!.Value.AddHours(1), null));
    }
}

[Collection(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.ColecaoInstantesEmResiduo.Name)]
public sealed class PrazoDoFormularioNoInicioDoEnvioEndpointTests(
    Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    private static readonly DateTimeOffset Dia11 = new(2027, 3, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task IniciarEnvio_PrazoProprioEncerrado_RecusaComCodigoDoFormulario()
    {
        (Guid processoId, Guid exigencia, _) = await PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero));
        fixture.Factory.Relogio.ParaNo(Dia11);
        using HttpResponseMessage resposta = await IniciarAsync(processoId, exigencia);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("uniplus.selecao.formulario_processo.envio_fora_do_prazo");
    }

    [Fact]
    public async Task IniciarEnvio_FormularioVizinhoSemPrazoProprio_AceitaDuranteAFase()
    {
        (Guid processoId, _, Guid exigencia) = await PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero));
        fixture.Factory.Relogio.ParaNo(Dia11);
        using HttpResponseMessage resposta = await IniciarAsync(processoId, exigencia);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task IniciarEnvio_FaseProrrogadaPorRetificacao_AceitaNaNovaData()
    {
        (Guid processoId, _, Guid exigencia) = await PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero), faseAdicional: true);
        fixture.Factory.Relogio.ParaNo(Dia11);
        using HttpResponseMessage antes = await IniciarAsync(processoId, exigencia);
        string corpoAntes = await antes.Content.ReadAsStringAsync();
        antes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpoAntes);
        corpoAntes.Should().Contain("uniplus.selecao.formulario_processo.envio_fora_do_prazo");
        await ProrrogarAsync(processoId);
        fixture.Factory.Relogio.ParaNo(Dia11);
        using HttpResponseMessage depois = await IniciarAsync(processoId, exigencia);
        depois.StatusCode.Should().Be(HttpStatusCode.Created, await depois.Content.ReadAsStringAsync());
    }

    private async Task ProrrogarAsync(Guid processoId)
    {
        fixture.Factory.Relogio.ParaNo(Dia11);
        using HttpClient client = fixture.Factory.CreateClient();
        Guid documento = await DocumentoDaRetificacaoAsync(processoId);
        (System.Text.Json.Nodes.JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        configuracao["cronograma"]!["fases"]![1]!["fim"] = "2027-03-20T23:59:00.000000Z";
        using HttpResponseMessage retificacao = await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(client, processoId, documento, configuracao, new DateOnly(2027, 3, 11));
        retificacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await retificacao.Content.ReadAsStringAsync());
    }

    private async Task<(Guid ProcessoId, Guid ExigenciaComPrazo, Guid ExigenciaSemPrazo)> PrepararAsync(DateTimeOffset fim, bool faseAdicional = false)
    {
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.Zero));
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processoId, Guid documentoId, Guid comPrazo, Guid semPrazo) = await SemearAsync(fim, faseAdicional);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage publicacao = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, processoId, documentoId, dataDoAto: new DateOnly(2027, 3, 1));
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
        await AguardarAtoAsync(processoId);
        using HttpResponseMessage inscricao = await EnviarComoCandidatoAsync(HttpMethod.Post, processoId, null, true);
        inscricao.StatusCode.Should().Be(HttpStatusCode.OK, await inscricao.Content.ReadAsStringAsync());
        return (processoId, comPrazo, semPrazo);
    }

    private async Task<(Guid ProcessoId, Guid DocumentoId, Guid ComPrazo, Guid SemPrazo)> SemearAsync(DateTimeOffset fim, bool faseAdicional)
    {
        Guid comPrazo = Guid.Empty;
        Guid semPrazo = Guid.Empty;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Prazos do envio {Guid.CreateVersion7()}",
            FimDasInscricoes = fim,
            FasesAdicionais = faseAdicional ? [FaseDoFormulario()] : [],
            Complementar = p => (comPrazo, semPrazo) = ConfigurarFormularios(p, faseAdicional),
        }, fixture.Factory.Relogio);
        return (processo.Id, documento.Id, comPrazo, semPrazo);
    }

    private async Task AguardarAtoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid atoId = db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId).Select(v => v.AtoCriadorId).Single();
        await AtoNoRegistroCentral.LerAsync(fixture.Factory, atoId);
    }

    private static (Guid ComPrazo, Guid SemPrazo) ConfigurarFormularios(ProcessoSeletivo processo, bool faseAdicional)
    {
        Guid faseId = processo.CronogramaFases.Single(f => f.Ordem == 1).Id;
        Guid faseDoFormulario = faseAdicional ? processo.CronogramaFases.Single(f => f.Ordem == 2).Id : faseId;
        processo.DefinirFormularioSemConjuntoBasico(FormulariosDoProcessoDeTeste.Habilitacao, faseId, false);
        processo.FormularioDoCodigo(FormulariosDoProcessoDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(
            new JanelaDeTempo(null, new DateTimeOffset(2027, 3, 10, 23, 59, 0, TimeSpan.Zero)));
        DocumentoExigido primeira = Exigencia(faseId, FormulariosDoProcessoDeTeste.Habilitacao, "documento_habilitacao");
        DefinirFormularioComplementar(processo, faseAdicional, faseDoFormulario);
        DocumentoExigido segunda = Exigencia(faseDoFormulario, faseAdicional ? "COMPLEMENTAR" : FormulariosDoProcessoDeTeste.Inscricao, "documento_inscricao");
        processo.DefinirDocumentosExigidos([
            RegraDeComprovacao.CriarRegraDeDocumento(primeira, 0).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(segunda, 1).Value!,
        ]).IsSuccess.Should().BeTrue();
        return (primeira.Id, segunda.Id);
    }

    private static void DefinirFormularioComplementar(ProcessoSeletivo processo, bool faseAdicional, Guid faseId)
    {
        if (faseAdicional)
        {
            processo.DefinirFormularioSemConjuntoBasico("COMPLEMENTAR", faseId, false);
        }
    }

    private static FaseCronograma FaseDoFormulario() => FaseCronograma.Criar(
        ChaveLocal.Criar("fase_complementar").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "COMPLEMENTAR", OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 3, 10, 23, 59, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], null), bancasRequeridas: []).Value!;

    private static Unifesspa.UniPlus.Selecao.Domain.Entities.DocumentoExigido Exigencia(Guid faseId, string formulario, string chave) =>
        Unifesspa.UniPlus.Selecao.Domain.Entities.DocumentoExigido.Criar(
            Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar(chave).Value!,
            new DocumentoExigidoDeclarado(
                new CopiaDoTipoDeDocumento(Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed.TipoDocumentoSeed.Itens[0].Id, "AUTODECLARACAO_ETNICO_RACIAL", "Autodeclaração étnico-racial", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(faseId, null, FormulariosDoProcessoDeTeste.Codigo(formulario)),
                new AplicabilidadeDaExigencia(Unifesspa.UniPlus.Selecao.Domain.Enums.Aplicabilidade.Geral, []),
                new IndeferimentoDoDocumento(true, null, [DocumentoExigidoBaseLegal.Criar("Res. Unifesspa 532/2021, art. 12", Unifesspa.UniPlus.Regras.Enums.TipoAbrangencia.InternaNorma, Unifesspa.UniPlus.Regras.Enums.StatusBaseLegal.Resolvido, null).Value!]),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!), null)).Value!;

    private async Task<Guid> DocumentoDaRetificacaoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processoId, Unifesspa.UniPlus.Selecao.Domain.Enums.FinalidadeDoDocumento.DocumentoDoEdital, "edital.pdf", TiposDeMidiaDeDocumento.Pdf, fixture.Factory.Relogio, TimeSpan.FromMinutes(15)).Value!;
        documento.Confirmar(1024, string.Concat(Enumerable.Repeat("ab01234567", 7))[..64], fixture.Factory.Relogio).IsSuccess.Should().BeTrue();
        db.DocumentosAPublicar.Add(documento);
        await db.SaveChangesAsync();
        return documento.Id;
    }

    private Task<HttpResponseMessage> IniciarAsync(Guid processoId, Guid exigenciaId) =>
        EnviarComoCandidatoAsync(HttpMethod.Post, processoId, new { exigenciaId, tipoDeMidia = "application/pdf", tamanhoBytes = 1024 }, false);

    private async Task<HttpResponseMessage> EnviarComoCandidatoAsync(HttpMethod metodo, Guid processoId, object? corpo, bool inscricao)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        string rota = $"/api/selecao/processos-seletivos/{processoId}/inscricao" + (inscricao ? "" : "/documentos/envios");
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.AuthorizationScheme, Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.UserIdHeader, "sub-prazos-do-envio");
        pedido.Headers.TryAddWithoutValidation(Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.CpfHeader, PersonasDeTeste.FernandaDrumond.Valor);
        pedido.Headers.TryAddWithoutValidation(Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.NameHeader, PersonasDeTeste.NomeFernandaDrumond);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        pedido.Headers.TryAddWithoutValidation("Accept", inscricao ? "application/vnd.uniplus.inscricao.v1+json" : "application/json");
        if (corpo is not null)
            pedido.Content = System.Net.Http.Json.JsonContent.Create(corpo);
        return await client.SendAsync(pedido);
    }
}
