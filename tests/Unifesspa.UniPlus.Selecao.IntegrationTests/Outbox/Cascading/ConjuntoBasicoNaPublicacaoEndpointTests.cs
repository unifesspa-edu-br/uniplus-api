namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CorpoDoCronogramaComMarca;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ConjuntoBasicoNaPublicacaoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A publicação sem os dados básicos da inscrição responde 422 no campo dos formulários")]
    public async Task Publicar_SemDadosBasicosDaInscricao_RecusaNoCampoDosFormularios()
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processoId, Guid documentoId) = await SemearAsync();
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicarAsync(client, processoId, documentoId);
        string codigo = ErrosDosFormulariosDoProcesso.Mapeamentos().Single(m => m.Key == FormularioProcessoErrorCodes.InscricaoSemConjuntoBasico).Value.Code;

        (await ErrosDaRecusaAsync(resposta)).Should().Contain(e => e.Codigo == codigo && e.Campo == "/formularios");
    }

    private async Task<(Guid ProcessoId, Guid DocumentoId)> SemearAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new()
        {
            Nome = $"Sem dados básicos {Guid.CreateVersion7()}",
            SemDadosBasicosNoFormularioDeInscricao = true,
        });
        return (processo.Id, documento.Id);
    }
}
