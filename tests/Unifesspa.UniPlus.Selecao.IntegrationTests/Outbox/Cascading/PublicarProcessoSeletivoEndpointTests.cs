namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using Wolverine.Tracking;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaPublicacaoDoProcessoSeletivo;


[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class PublicarProcessoSeletivoEndpointTests
{
    private readonly CascadingFixture _fixture;
    private readonly ApoioDaPublicacaoDoProcessoSeletivo _apoio;

    public PublicarProcessoSeletivoEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
        _apoio = new ApoioDaPublicacaoDoProcessoSeletivo(fixture);
    }

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao dispara cascading e executa ProcessoPublicadoEvent no handler produtivo")]
    public async Task Publicar_FluxoCompleto_DispatchaCascadingMessages()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();

        (Guid processoId, Guid documentoId) = await SemearAsync(api, nameof(Publicar_FluxoCompleto_DispatchaCascadingMessages));

        HttpResponseMessage? response = null;
        ITrackedSession sessao = await EsperaPeloProcessoPublicado.RastrearAsync(api, processoId, async () =>
            response = await PostPublicarAsync(client, processoId, documentoId, MakeIdempotencyKey()), TimeSpan.FromSeconds(15));
        response!.StatusCode.Should().Be(HttpStatusCode.NoContent);
        EsperaPeloProcessoPublicado.Evento(sessao, processoId).Should().NotBeNull();
        await ConferirProcessoPublicadoAsync(api, processoId);
    }

    private static async Task ConferirProcessoPublicadoAsync(CascadingApiFactory api, Guid processoId)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo? persistido = await db.ProcessosSeletivos.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == processoId);
        persistido.Should().NotBeNull();
        persistido!.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Publicado);
    }

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao retorna 404 quando o processo não existe")]
    public async Task Publicar_QuandoProcessoNaoExiste_Retorna404()
    {
        CascadingApiFactory api = _fixture.Factory;

        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();

        Guid inexistente = Guid.CreateVersion7();

        HttpResponseMessage response = await PostPublicarAsync(client, inexistente, Guid.CreateVersion7(), MakeIdempotencyKey());

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
    }

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao com keys diferentes — segunda chamada retorna 422 TransicaoInvalida")]
    public async Task Publicar_QuandoJaPublicado_Retorna422()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processoId, Guid documentoId) = await SemearAsync(api, nameof(Publicar_QuandoJaPublicado_Retorna422));
        HttpResponseMessage primeira = await PostPublicarAsync(client, processoId, documentoId, MakeIdempotencyKey());
        primeira.StatusCode.Should().Be(HttpStatusCode.NoContent);
        HttpResponseMessage segunda = await PostPublicarAsync(client, processoId, documentoId, MakeIdempotencyKey());
        await ConferirTransicaoInvalidaAsync(segunda);
    }

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao com cadastro próprio não conforme — 422 ConformidadeInsuficiente inclui pendencias (CA-04, regressão)")]
    public async Task Publicar_QuandoCadastroProprioNaoConforme_Retorna422ComPendencias() =>
        await _apoio.AssertGateEstruturalNaoConformeAsync(
            (db, nome) => ProcessoSeletivoPendenciasSeeder.SemearComCadastroProprioNaoConformeAsync(db, nome),
            "uniplus.selecao.processo_seletivo.conformidade_insuficiente",
            "atendimento_especializado_ausente",
            nameof(Publicar_QuandoCadastroProprioNaoConforme_Retorna422ComPendencias));

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao com cronograma não conforme (InscricaoPropria sem fase de coleta) — 422 inclui pendencias (CA-01)")]
    public async Task Publicar_QuandoCronogramaNaoConforme_Retorna422ComPendencias() =>
        await _apoio.AssertGateEstruturalNaoConformeAsync(
            ProcessoSeletivoPendenciasSeeder.SemearComCronogramaNaoConformeAsync,
            "uniplus.selecao.processo_seletivo.inscricao_propria_sem_fase_de_coleta",
            "cronograma_inscricao_propria_sem_fase_de_coleta",
            nameof(Publicar_QuandoCronogramaNaoConforme_Retorna422ComPendencias));

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao com fase sem unidade responsável — 422 inclui pendencias e cita a fase")]
    public async Task Publicar_QuandoFaseSemUnidadeResponsavel_Retorna422ComPendencias() =>
        await _apoio.AssertGateEstruturalNaoConformeAsync(
            ProcessoSeletivoPendenciasSeeder.SemearComFaseSemUnidadeResponsavelAsync,
            "uniplus.selecao.processo_seletivo.fase_sem_unidade_responsavel",
            "cronograma_fase_sem_unidade_responsavel",
            nameof(Publicar_QuandoFaseSemUnidadeResponsavel_Retorna422ComPendencias));

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao com preenchimento das vagas não conforme — 422 inclui pendências (CA-02)")]
    public async Task Publicar_QuandoPreenchimentoNaoConforme_Retorna422ComPendencias() =>
        await _apoio.AssertGateEstruturalNaoConformeAsync(
            ProcessoSeletivoPendenciasSeeder.SemearComPreenchimentoNaoConformeAsync,
            "uniplus.selecao.preenchimento_das_vagas.modalidade_ofertada_sem_posicao",
            "uniplus.selecao.preenchimento_das_vagas.modalidade_ofertada_sem_posicao:preenchimentoDasVagas.ordemDeOcupacao",
            nameof(Publicar_QuandoPreenchimentoNaoConforme_Retorna422ComPendencias));

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao sem preenchimento das vagas — 422 inclui pendência")]
    public async Task Publicar_QuandoPreenchimentoAusente_Retorna422ComPendencia() =>
        await _apoio.AssertGateEstruturalNaoConformeAsync(
            ProcessoSeletivoPendenciasSeeder.SemearComPreenchimentoAusenteAsync,
            "uniplus.selecao.preenchimento_das_vagas.nao_declarado",
            "uniplus.selecao.preenchimento_das_vagas.nao_declarado:preenchimentoDasVagas",
            nameof(Publicar_QuandoPreenchimentoAusente_Retorna422ComPendencia));

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao com pré-canonicalização não conforme (CONDICIONAL vazia) — 422 inclui pendencias (CA-03)")]
    public async Task Publicar_QuandoPreCanonicalizacaoNaoConforme_Retorna422ComPendencias() =>
        await _apoio.AssertGateEstruturalNaoConformeAsync(
            ProcessoSeletivoPendenciasSeeder.SemearComPreCanonicalizacaoNaoConformeAsync,
            "uniplus.selecao.documento_exigido.condicional_vazia_determina_resultado",
            "exigencia_condicional_vazia_determina_resultado",
            nameof(Publicar_QuandoPreCanonicalizacaoNaoConforme_Retorna422ComPendencias));

    [Fact(DisplayName =
        "As pendências do 422 da publicação têm a MESMA identidade que o checklist de GET /conformidade — preview obsoleto e recusa são comparáveis por código e dimensão")]
    public async Task Publicar_Recusado_PendenciasCasamComOChecklistDoPreview()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) =
            await ProcessoSeletivoPendenciasSeeder.SemearComCronogramaNaoConformeAsync(
                db, $"{nameof(Publicar_Recusado_PendenciasCasamComOChecklistDoPreview)} {Guid.CreateVersion7()}");
        (string Codigo, string Dimensao)[] reprovados = await ObterReprovadosNoPreviewAsync(client, processo.Id);
        HttpResponseMessage recusa = await PostPublicarAsync(client, processo.Id, documento.Id, MakeIdempotencyKey());
        await ConferirPendenciasDaRecusaAsync(recusa, reprovados);
    }

    private static async Task ConferirTransicaoInvalidaAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.processo_seletivo.transicao_invalida");
        // CA-07: processo já publicado tem o checklist estrutural 100% verde —
        // "pendencias" nunca aparece vazio, e aqui nem deveria aparecer.
        doc.RootElement.TryGetProperty("pendencias", out _).Should().BeFalse();
    }

    private static async Task<(string Codigo, string Dimensao)[]> ObterReprovadosNoPreviewAsync(HttpClient client, Guid processoId)
    {
        HttpResponseMessage preview = await GetConformidadeAsync(client, processoId);
        preview.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument checklist = JsonDocument.Parse(await preview.Content.ReadAsStringAsync());
        (string Codigo, string Dimensao)[] reprovadosNoPreview =
        [
            .. checklist.RootElement.GetProperty("itens").EnumerateArray()
                .Where(i => !i.GetProperty("ok").GetBoolean())
                .Select(i => (i.GetProperty("codigo").GetString()!, i.GetProperty("dimensao").GetString()!)),
        ];
        reprovadosNoPreview.Should().NotBeEmpty("pré-condição: o cenário semeado tem pendência estrutural");
        return reprovadosNoPreview;
    }

    private static async Task ConferirPendenciasDaRecusaAsync(
        HttpResponseMessage recusa, (string Codigo, string Dimensao)[] reprovadosNoPreview)
    {
        recusa.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await recusa.Content.ReadAsStringAsync());
        (string Codigo, string Dimensao)[] naRecusa =
        [
            .. problema.RootElement.GetProperty("pendencias").EnumerateArray()
                .Select(p => (p.GetProperty("codigo").GetString()!, p.GetProperty("dimensao").GetString()!)),
        ];
        naRecusa.Should().BeEquivalentTo(reprovadosNoPreview,
            "é a correspondência que permite ao cliente descobrir que o preview aprovado ficou obsoleto e levar "
            + "quem publica à mesma seção do editor, sem comparar frases");
        problema.RootElement.GetProperty("pendencias").EnumerateArray()
            .Should().AllSatisfy(p => p.GetProperty("mensagem").GetString().Should().NotBeNullOrWhiteSpace());
    }
}
