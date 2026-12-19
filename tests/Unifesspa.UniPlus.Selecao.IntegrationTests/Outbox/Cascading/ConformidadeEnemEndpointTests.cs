namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>
/// A conformidade do processo baseado em ENEM com cálculo local pelo HTTP: publicar e retificar
/// recusam a oferta sem grupo de área com o mesmo item do checklist estrutural.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ConformidadeEnemEndpointTests
{
    private const string ItemOfertaSemGrupo = "distribuicao_vagas_oferta_sem_grupo_area_enem";

    private readonly CascadingFixture _fixture;

    public ConformidadeEnemEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "POST /publicacao de processo ENEM com cálculo local e oferta sem grupo — 422 ConformidadeInsuficiente com o item da oferta nas pendências")]
    public async Task Publicar_OfertaSemGrupo_Retorna422ComOItem()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await SemearAsync(api, nameof(Publicar_OfertaSemGrupo_Retorna422ComOItem), ofertaComGrupo: false);
        Guid oferta = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;

        HttpResponseMessage response = await PostAsync(client, $"{processo.Id}/publicacao", NovoCorpoPublicacao(documento.Id));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.conformidade_insuficiente");
        JsonElement pendencia = doc.RootElement.GetProperty("pendencias").EnumerateArray()
            .Single(e => e.GetProperty("codigo").GetString() == ItemOfertaSemGrupo);
        pendencia.GetProperty("mensagem").GetString().Should().Contain(oferta.ToString());
    }

    [Fact(DisplayName = "POST /retificacoes de processo ENEM com cálculo local cuja oferta ficou sem grupo — 422 ConformidadeInsuficiente com a oferta no detalhe")]
    public async Task Retificar_OfertaSemGrupo_Retorna422ComOItem()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await SemearAsync(api, nameof(Retificar_OfertaSemGrupo_Retorna422ComOItem), ofertaComGrupo: true);
        Guid oferta = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;

        await PubliqueAsync(client, processo.Id, documento.Id);
        Guid documentoRetificacao = await ArrumeRetificacaoComAOfertaSemGrupoAsync(api, processo.Id);
        HttpResponseMessage response = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(client, processo.Id, NovoCorpoRetificacao(documentoRetificacao));

        await ConfiraConformidadeInsuficienteComAOfertaNoDetalheAsync(response, oferta);
    }

    [Fact]
    public async Task Retificar_FaseSemUnidadeResponsavel_Recusa()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await SemearAsync(api, nameof(Retificar_FaseSemUnidadeResponsavel_Recusa), ofertaComGrupo: true);
        await PubliqueAsync(client, processo.Id, documento.Id);
        Guid documentoRetificacao = await RetirarUnidadeESemearDocumentoAsync(api, processo.Id);

        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(client, processo.Id, NovoCorpoRetificacao(documentoRetificacao));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        conteudo.Should().Contain("uniplus.selecao.processo_seletivo.fase_sem_unidade_responsavel");
    }

    private static async Task<Guid> RetirarUnidadeESemearDocumentoAsync(CascadingApiFactory api, Guid processoId)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await db.Database.ExecuteSqlAsync($"UPDATE selecao.fases_cronograma SET unidade_responsavel_origem_id = NULL, unidade_responsavel_codigo = NULL, unidade_responsavel_sigla = NULL, unidade_responsavel_nome = NULL WHERE processo_seletivo_id = {processoId}");
        return await SemeieODocumentoDaRetificacaoAsync(db, processoId);
    }

    private static async Task PubliqueAsync(HttpClient client, Guid processoId, Guid documentoId)
    {
        await PreenchimentoHttpDeTeste.DeclararAmplaAsync(client, processoId);
        using HttpResponseMessage response = await PostAsync(client, $"{processoId}/publicacao", NovoCorpoPublicacao(documentoId));
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static async Task<Guid> ArrumeRetificacaoComAOfertaSemGrupoAsync(CascadingApiFactory api, Guid processoId)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await RemovaOCodigoDoGrupoDeAreaAsync(db, processoId);
        return await SemeieODocumentoDaRetificacaoAsync(db, processoId);
    }

    // Correção de dados sobre o processo publicado: o grupo perde o código, e o EF
    // devolve a oferta sem grupo.
    private static async Task RemovaOCodigoDoGrupoDeAreaAsync(UniPlusDbContext db, Guid processoId) =>
        await db.Database.ExecuteSqlAsync(
            $"UPDATE selecao.configuracoes_de_vagas SET grupo_area_enem_codigo = NULL WHERE processo_seletivo_id = {processoId}");

    private static async Task<Guid> SemeieODocumentoDaRetificacaoAsync(UniPlusDbContext db, Guid processoId)
    {
        DocumentoAPublicar retificacao = DocumentoAPublicar.IniciarPendente(processoId, FinalidadeDoDocumento.DocumentoDoEdital, "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(retificacao).Confirmar(2048, string.Concat(Enumerable.Repeat("cd45670189", 7))[..64], TimeProvider.System)
            .IsSuccess.Should().BeTrue();
        await db.DocumentosAPublicar.AddAsync(retificacao);
        await db.SaveChangesAsync();
        return retificacao.Id;
    }

    private static async Task ConfiraConformidadeInsuficienteComAOfertaNoDetalheAsync(HttpResponseMessage response, Guid oferta)
    {
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.conformidade_insuficiente");
        // A resposta de retificar não traz as pendências: a oferta pendente vem no detalhe.
        doc.RootElement.GetProperty("detail").GetString().Should().Contain(oferta.ToString());
    }

    private static async Task<(ProcessoSeletivo Processo, DocumentoAPublicar Documento)> SemearAsync(
        CascadingApiFactory api, string nome, bool ofertaComGrupo)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await ProcessoSeletivoEnemComCalculoLocalSeeder.SemearAsync(db, $"{nome} {Guid.CreateVersion7()}", ofertaComGrupo);
    }

    private static object Ato(string tipoAtoCodigo) => new
    {
        orgao = "CEPS",
        serie = "EDITAL",
        ano = 2026,
        dataDoAto = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        assinante = "Diretor do CEPS",
        tipoAtoCodigo,
    };

    private static object NovoCorpoPublicacao(Guid documentoEditalId) => new
    {
        numero = "001/2026",
        documentoEditalId,
        ato = Ato("EDITAL_ABERTURA"),
    };

    private static object NovoCorpoRetificacao(Guid documentoEditalId) => new
    {
        motivo = "Correção do grupo de área da oferta",
        numero = "001/2026-R1",
        documentoEditalId,
        ato = Ato("EDITAL_RETIFICACAO"),
    };

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string rota, object corpo)
    {
        using HttpRequestMessage request = new(HttpMethod.Post,
            new Uri($"/api/selecao/processos-seletivos/{rota}", UriKind.Relative))
        {
            Content = JsonContent.Create(corpo),
        };
        ApoioDaPublicacaoDoProcessoSeletivo.AppendTestAuth(request);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", ApoioDaPublicacaoDoProcessoSeletivo.MakeIdempotencyKey());
        return await client.SendAsync(request).ConfigureAwait(false);
    }
}
