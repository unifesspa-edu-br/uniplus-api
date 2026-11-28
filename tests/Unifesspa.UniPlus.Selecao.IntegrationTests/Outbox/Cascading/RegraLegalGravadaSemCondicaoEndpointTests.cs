namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaPublicacaoDoProcessoSeletivo;

/// <summary>
/// A publicação recusa a regra de modalidades mínimas que ficou gravada sem nenhum código, e não a trata como cumprida:
/// a escrita de hoje recusa essa forma, mas um script de banco a produz, então a linha é alterada direto no banco.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class RegraLegalGravadaSemCondicaoEndpointTests
{
    private readonly CascadingFixture _fixture;

    public RegraLegalGravadaSemCondicaoEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = "POST /processos-seletivos/{id}/publicacao com regra de modalidades mínimas gravada sem nenhum código — 422 de regra legal que não pode ser avaliada")]
    public async Task Publicar_ComRegraDeModalidadesMinimasGravadaVazia_Retorna422DeRegraInavaliavel()
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await SemearProcessoPublicavelAsync(db);
        Guid regraId = await SemearRegraGravadaSemCodigosAsync(db);
        try
        {
            using HttpResponseMessage response = await PublicarAsync(processo.Id, documento.Id);

            await ConferirRegraInavaliavelAsync(response);
        }
        finally
        {
            await DesativarRegraAsync(db, regraId);
        }
    }

    private async Task<(ProcessoSeletivo Processo, DocumentoAPublicar Documento)> SemearProcessoPublicavelAsync(UniPlusDbContext db)
    {
        await TiposDeAtoSeeder.SemearAsync(_fixture.Factory.Services);
        return await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            db, new OpcoesDoProcessoSeletivoPublicavel { Nome = nameof(Publicar_ComRegraDeModalidadesMinimasGravadaVazia_Retorna422DeRegraInavaliavel) });
    }

    private async Task<HttpResponseMessage> PublicarAsync(Guid processoId, Guid documentoId)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        return await PostPublicarAsync(client, processoId, documentoId, MakeIdempotencyKey());
    }

    private static async Task ConferirRegraInavaliavelAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument corpo = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.processo_seletivo.regra_legal_inavaliavel");
    }

    private static async Task<Guid> SemearRegraGravadaSemCodigosAsync(UniPlusDbContext db)
    {
        Guid regraId = await SemearRegraDeModalidadesMinimasAsync(db);
        await EsvaziarOsCodigosDaRegraAsync(db, regraId);

        return regraId;
    }

    private static async Task<Guid> SemearRegraDeModalidadesMinimasAsync(UniPlusDbContext db)
    {
        ObrigatoriedadeLegal regra = ObrigatoriedadeLegal.Criar(
            TodosOsTiposDeProcesso.Codigo,
            CategoriaObrigatoriedade.Outros,
            $"TEST_VAZIA_{Guid.CreateVersion7():N}".ToUpperInvariant(),
            new ModalidadesMinimas(["LB_PPI"]),
            new TextoNormativo("Modalidades mínimas de teste", "Base legal de teste", null, null),
            new DateOnly(2020, 1, 1),
            null).Value!;

        ObrigatoriedadeLegalRepository repositorio = new(db);
        await repositorio.AdicionarAsync(regra, CancellationToken.None);
        await db.SaveChangesAsync();

        return regra.Id;
    }

    private static Task<int> EsvaziarOsCodigosDaRegraAsync(UniPlusDbContext db, Guid regraId)
    {
        string[] caminho = ["codigos"];
        return db.Database.ExecuteSqlAsync(
            $"UPDATE selecao.obrigatoriedades_legais SET condicoes = jsonb_set(condicoes, {caminho}, '[]'::jsonb) WHERE id = {regraId}");
    }

    /// <summary>
    /// A regra vale para todos os tipos de processo e não tem fim de vigência: sem desativá-la, ela passaria a recusar
    /// as publicações seguintes do mesmo banco, compartilhado pela coleção inteira.
    /// </summary>
    private static Task<int> DesativarRegraAsync(UniPlusDbContext db, Guid regraId) =>
        db.Database.ExecuteSqlAsync($"UPDATE selecao.obrigatoriedades_legais SET is_deleted = true WHERE id = {regraId}");
}
