namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoProcessoConformeSemeado;

/// <summary>
/// A classificação baseada em ENEM que calcula pelos pesos por área, sem resolução declarada ou sem nenhum grupo no
/// quadro, aparece no checklist só com o item da resolução em vermelho, e a publicação a recusa. A escrita de hoje
/// recusa esses dois estados, mas um script de banco os produz, então a linha é alterada direto no banco.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ResolucaoDePesosPorAreaAusenteEndpointTests
{
    private const string ItemDaResolucao = "classificacao_resolucao_peso_area_enem_ausente";
    private const string ItemDoDesempateSemQuadro = "desempate_area_enem_sem_quadro";

    private readonly CascadingFixture _fixture;

    public ResolucaoDePesosPorAreaAusenteEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = "ENEM com cálculo local sem resolução gravada — só o item da resolução fica vermelho, o item do desempate sem quadro segue no checklist, e a publicação recusa")]
    public async Task ResolucaoAusente_SoOItemDaResolucaoFicaVermelho()
    {
        string[] itens = await ProvarSomenteAResolucaoAusenteAsync(
            nameof(ResolucaoAusente_SoOItemDaResolucaoFicaVermelho),
            (db, processo) => db.Database.ExecuteSqlAsync(
                $"UPDATE selecao.configuracoes_classificacao SET resolucao_peso_area_enem = NULL WHERE processo_seletivo_id = {processo.Id}"));

        itens.Should().Contain(ItemDoDesempateSemQuadro);
    }

    [Fact(DisplayName = "ENEM com cálculo local com resolução gravada em branco — só o item da resolução fica vermelho, o item do desempate sem quadro segue no checklist, e a publicação recusa")]
    public async Task ResolucaoEmBranco_SoOItemDaResolucaoFicaVermelho()
    {
        string[] itens = await ProvarSomenteAResolucaoAusenteAsync(
            nameof(ResolucaoEmBranco_SoOItemDaResolucaoFicaVermelho),
            (db, processo) => db.Database.ExecuteSqlAsync(
                $"UPDATE selecao.configuracoes_classificacao SET resolucao_peso_area_enem = '   ' WHERE processo_seletivo_id = {processo.Id}"));

        itens.Should().Contain(ItemDoDesempateSemQuadro);
    }

    [Fact(DisplayName = "ENEM com cálculo local e desempate por área, com o quadro gravado sem nenhum grupo — só o item da resolução fica vermelho, sem o item do desempate sem quadro, e a publicação recusa")]
    public async Task QuadroSemGrupos_NaoAbreSegundoVermelhoPelaMesmaCausa()
    {
        string[] itens = await ProvarSomenteAResolucaoAusenteAsync(
            nameof(QuadroSemGrupos_NaoAbreSegundoVermelhoPelaMesmaCausa),
            async (db, processo) =>
            {
                await DeclararODesempatePorAreaAsync(db, processo.Id);
                await db.Database.ExecuteSqlAsync(
                    $"DELETE FROM selecao.grupos_do_quadro_de_pesos WHERE configuracao_classificacao_id IN (SELECT id FROM selecao.configuracoes_classificacao WHERE processo_seletivo_id = {processo.Id})");
            });

        itens.Should().NotContain(
            ItemDoDesempateSemQuadro, "sairia verde com a descrição de que há quadro, justamente quando ele falta");
    }

    private async Task<string[]> ProvarSomenteAResolucaoAusenteAsync(string nome, Func<UniPlusDbContext, ProcessoSeletivo, Task> provocarAFalta)
    {
        await TiposDeAtoSeeder.SemearAsync(_fixture.Factory.Services);
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoEnemComCalculoLocalSeeder.SemearAsync(
            db, $"{nome} {Guid.CreateVersion7()}", ofertaComGrupo: true);
        await provocarAFalta(db, processo);

        using HttpClient client = _fixture.Factory.CreateClient();
        await PreenchimentoHttpDeTeste.DeclararAmplaAsync(client, processo.Id);
        string[] itens = await ConferirSoOItemDaResolucaoVermelhoAsync(client, processo.Id);
        await ConferirPublicacaoRecusadaAsync(client, processo.Id, documento.Id);

        return itens;
    }

    private static async Task DeclararODesempatePorAreaAsync(UniPlusDbContext db, Guid processoId)
    {
        ProcessoSeletivo processo = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterComConfiguracaoAsync(processoId))!;
        CriterioDesempate criterio = CriterioDesempate.Criar(
            1, RegraDoCatalogo(db, RegraDeDesempate.MaiorNotaPorAreaDoEnem.Codigo()), new ParametrosDesempateMaiorNotaAreaEnem(["REDACAO"])).Value!;
        processo.DefinirCriteriosDesempate([criterio]).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
    }

    private static async Task<string[]> ConferirSoOItemDaResolucaoVermelhoAsync(HttpClient client, Guid processoId)
    {
        using HttpResponseMessage resposta = await GetConformidadeAsync(client, processoId);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument checklist = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement[] itens = [.. checklist.RootElement.GetProperty("itens").EnumerateArray().Select(static i => i.Clone())];

        JsonElement[] vermelhos = [.. itens.Where(static i => !i.GetProperty("ok").GetBoolean())];
        vermelhos.Select(static i => i.GetProperty("codigo").GetString()).Should().Equal(ItemDaResolucao);
        vermelhos.Single().GetProperty("dimensao").GetString().Should().Be(DimensaoConformidade.Classificacao);

        return [.. itens.Select(static i => i.GetProperty("codigo").GetString()!)];
    }

    private static async Task ConferirPublicacaoRecusadaAsync(HttpClient client, Guid processoId, Guid documentoId)
    {
        using HttpResponseMessage resposta = await PostPublicarAsync(client, processoId, documentoId, MakeIdempotencyKey());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.processo_seletivo.conformidade_insuficiente");
        problema.RootElement.GetProperty("pendencias").EnumerateArray()
            .Select(static p => p.GetProperty("codigo").GetString()).Should().Contain(ItemDaResolucao);
    }
}
