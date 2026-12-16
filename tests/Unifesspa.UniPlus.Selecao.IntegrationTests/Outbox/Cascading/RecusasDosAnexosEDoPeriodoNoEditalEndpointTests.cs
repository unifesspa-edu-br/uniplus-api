namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;
using Domain.Enums;
using Domain.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDasRecusasDoDocumentoEDoTipoNoEdital;

/// <summary>
/// A publicação recusa anexo pendente e período invertido; a retificação recusa documento repetido e período invertido.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class RecusasDosAnexosEDoPeriodoNoEditalEndpointTests
{
    private const string CodigoDaRepeticao = "uniplus.selecao.anexo_do_edital.repetido";
    private const string CodigoDoPeriodo = "uniplus.selecao.dados_edital.periodo_inscricao_invalido";

    private static readonly FakeTimeProvider Relogio = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private readonly CascadingFixture _fixture;

    public RecusasDosAnexosEDoPeriodoNoEditalEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/publicacao com período invertido e anexo pendente — 422 com ambas as recusas")]
    public async Task Publicar_PeriodoInvertidoEAnexoPendente_Retorna422ComAsDuasRecusas()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processoId, Guid documentoEdital) = await SemearProcessoSemFaseDeColetaAsync(api, nameof(Publicar_PeriodoInvertidoEAnexoPendente_Retorna422ComAsDuasRecusas));
        await SemearAnexoPendenteAsync(api, processoId);

        using HttpResponseMessage resposta = await PostPublicacaoAsync(client, processoId, CorpoDaPublicacao(documentoEdital));

        await ConferirPendenteEPeriodoAsync(resposta);
        (await ContarVersoesAsync(api, processoId)).Should().Be(0, "a recusa não deixou nada gravado");
    }

    [Fact(DisplayName =
        "POST /processos-seletivos/{id}/retificacoes com o fim do período antes do início e o mesmo documento em dois anexos — 422 com a repetição e o período, cada um no seu campo, e nada gravado")]
    public async Task Retificar_PeriodoInvertidoEAnexoRepetido_Retorna422ComAsDuasRecusas()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processoId, Guid documentoDaAbertura) = await SemearProcessoSemFaseDeColetaAsync(api, nameof(Retificar_PeriodoInvertidoEAnexoRepetido_Retorna422ComAsDuasRecusas));
        using HttpResponseMessage publicacao = await PostPublicarAsync(client, processoId, documentoDaAbertura, MakeIdempotencyKey(), comPeriodoDeInscricao: true);
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
        Guid anexo = await SemearAnexoConfirmadoAsync(api, processoId);

        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(
            client, processoId, CorpoDaRetificacaoComAnexosEPeriodo(documentoDaAbertura, anexo));

        await ConferirRepeticaoEPeriodoAsync(resposta);
        (await ContarVersoesAsync(api, processoId)).Should().Be(1, "a recusa não deixou nada gravado");
    }

    private static object CorpoDaPublicacao(Guid documentoEditalId) => new
    {
        numero = "001/2026",
        documentoEditalId,
        periodoInscricaoInicio = PeriodoInvertido.Inicio,
        periodoInscricaoFim = PeriodoInvertido.Fim,
        ato = AtoDoEdital(),
    };

    private static object CorpoDaRetificacaoComAnexosEPeriodo(Guid documentoEditalId, Guid anexoId) => new
    {
        motivo = "Correção do prazo de inscrição",
        numero = "001/2026-R1",
        documentoEditalId,
        periodoInscricaoInicio = PeriodoInvertido.Inicio,
        periodoInscricaoFim = PeriodoInvertido.Fim,
        anexos = DoisAnexosDoMesmoDocumento(anexoId),
        ato = AtoDoEdital(),
    };

    private static (DateTimeOffset Inicio, DateTimeOffset Fim) PeriodoInvertido =>
        (new DateTimeOffset(2026, 2, 28, 23, 59, 59, TimeSpan.FromHours(-3)), new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3)));

    private static object[] DoisAnexosDoMesmoDocumento(Guid documentoId) =>
        [new { documentoId, nome = "Quadro de vagas" }, new { documentoId, nome = "Quadro de vagas revisado" }];

    internal static object AtoDoEdital() => new
    {
        orgao = "CEPS",
        serie = "EDITAL",
        ano = 2026,
        dataDoAto = "2026-01-01",
        assinante = "Diretor do CEPS",
        tipoAtoCodigo = "EDITAL_ABERTURA",
    };

    // O processo de resultado importado não tem fase que colete inscrição: o período vai no pedido, e é nele que as recusas se apontam.
    internal static async Task<(Guid ProcessoId, Guid DocumentoId)> SemearProcessoSemFaseDeColetaAsync(CascadingApiFactory api, string nome)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            db, OpcoesDoProcessoDeResultadoImportado($"{nome} {Guid.CreateVersion7()}"));
        processo.DefinirImportacaoDoResultado([new RelatorioInformado("INEP_RETORNO_ENEM", "v1")], processo.CronogramaFases[0].Id).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();

        return (processo.Id, documento.Id);
    }

    private static OpcoesDoProcessoSeletivoPublicavel OpcoesDoProcessoDeResultadoImportado(string nome) => new()
    {
        Nome = nome,
        Origem = OrigemCandidatos.ImportacaoExterna,
        ComBancaDeImportacaoDeCandidatos = true,
        ComCicloDeRecurso = true,
        SemEtapas = true,
    };

    internal static async Task<Guid> SemearAnexoPendenteAsync(CascadingApiFactory api, Guid processoId, string nomeArquivo = "quadro.pdf")
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar anexo = DocumentoAPublicar.IniciarPendente(
            processoId, FinalidadeDoDocumento.AnexoDoEdital, nomeArquivo, TiposDeMidiaDeArquivo.Pdf, Relogio, TimeSpan.FromMinutes(15)).Value!;
        await db.DocumentosAPublicar.AddAsync(anexo);
        await db.SaveChangesAsync();
        return anexo.Id;
    }

    private static async Task ConferirPendenteEPeriodoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString()))
            .Should().Equal(("anexos[0].documentoId", "uniplus.selecao.anexo_do_edital.nao_confirmado"), ("periodoInscricaoFim", CodigoDoPeriodo));
    }

    internal static async Task<Guid> SemearAnexoConfirmadoAsync(CascadingApiFactory api, Guid processoId, string nomeArquivo = "quadro.pdf")
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar anexo = DocumentoAPublicar.IniciarPendente(
            processoId, FinalidadeDoDocumento.AnexoDoEdital, nomeArquivo, TiposDeMidiaDeArquivo.Pdf, Relogio, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(anexo).Confirmar(2048, string.Concat(Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N")), Relogio).IsSuccess.Should().BeTrue();
        await db.DocumentosAPublicar.AddAsync(anexo);
        await db.SaveChangesAsync();

        return anexo.Id;
    }

    internal static async Task<HttpResponseMessage> PostPublicacaoAsync(HttpClient client, Guid processoId, object corpo)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processoId}/publicacao", UriKind.Relative))
        {
            Content = JsonContent.Create(corpo),
        };
        AppendTestAuth(request);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", MakeIdempotencyKey());

        return await client.SendAsync(request).ConfigureAwait(false);
    }

    /// <summary>422 com a repetição dos anexos e o período, nessa ordem, cada um no seu campo; o código da resposta é o da repetição.</summary>
    private static async Task ConferirRepeticaoEPeriodoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("code").GetString().Should().Be(CodigoDaRepeticao);
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString()))
            .Should().Equal(("anexos[1].documentoId", CodigoDaRepeticao), ("periodoInscricaoFim", CodigoDoPeriodo));
    }
}
