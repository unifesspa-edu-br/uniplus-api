namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>O resultado definitivo espera o fim do prazo de recurso contra o preliminar, pelos endpoints no host real.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class DefinitivoEsperaOsRecursosEndpointTests(CascadingFixture fixture)
{
    private const string PrazoAberto = "uniplus.selecao.ato_do_processo.prazo_de_recurso_aberto";
    private const string SemPrazoRegistrado = "uniplus.selecao.ato_do_processo.prazo_de_recurso_nao_registrado";

    [Fact(DisplayName = "Do preliminar ao definitivo: recusa com o prazo de recurso aberto e aceita depois do fim dele")]
    public async Task DoPreliminarAoDefinitivo()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(DoPreliminarAoDefinitivo));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await ExigirRecusasDoDefinitivoAsync(processo, PrazoAberto);
        Guid definitivo = await processo.PublicarDepoisDosPrazosDeRecursoAsync(processo.Itens.DefinitivoDaFase);

        await ConferirPublicadoAsync(processo, definitivo);
    }

    [Fact(DisplayName = "O preliminar sem prazo registrado impede o definitivo até a retificação pedir novo preliminar e o prazo dele acabar")]
    public async Task PreliminarSemPrazoRegistrado_ExigeNovoPreliminar()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(PreliminarSemPrazoRegistrado_ExigeNovoPreliminar));
        Guid primeiro = await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await ApagarOPrazoAsync(processo);
        await ExigirRecusasDoDefinitivoAsync(processo, SemPrazoRegistrado);
        await ProcessoComCicloNovoAberto.Sobre(processo, primeiro).RetificarDeclarandoOCicloNovoAsync("001/2026-R1");
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        Guid definitivo = await processo.PublicarDepoisDosPrazosDeRecursoAsync(processo.Itens.DefinitivoDaFase);

        await ConferirPublicadoAsync(processo, definitivo);
    }

    private static async Task ExigirRecusasDoDefinitivoAsync(ProcessoComResultadosPreliminares processo, params string[] codigos)
    {
        using HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            processo.Client, processo.ProcessoId, processo.Itens.DefinitivoDaFase, await processo.DocumentoDoItemAsync());
        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Equal(codigos);
    }

    private static async Task ConferirPublicadoAsync(ProcessoComResultadosPreliminares processo, Guid definitivo)
    {
        JsonElement item = await PublicarProdutoDoEditalEndpointTests.ItemAsync(
            processo.Client, processo.ProcessoId, processo.Itens.DefinitivoDaFase);
        item.GetProperty("ato").GetProperty("id").GetGuid().Should().Be(definitivo);
    }

    // O prazo é somente de inserção: o gatilho fica suspenso só nesta transação, para reproduzir o preliminar publicado sem ele.
    private static async Task ApagarOPrazoAsync(ProcessoComResultadosPreliminares processo)
    {
        await using AsyncServiceScope escopo = processo.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Database.BeginTransactionAsync();
        await banco.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        await banco.Database.ExecuteSqlAsync($"DELETE FROM selecao.prazos_de_recurso WHERE processo_seletivo_id = {processo.ProcessoId}");
        await banco.Database.CommitTransactionAsync();
    }
}
