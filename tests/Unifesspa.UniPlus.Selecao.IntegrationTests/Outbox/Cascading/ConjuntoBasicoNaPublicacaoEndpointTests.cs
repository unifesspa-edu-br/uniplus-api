namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CorpoDoCronogramaComMarca;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ConjuntoBasicoNaPublicacaoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A publicação do processo sem os dados básicos no formulário de inscrição repõe o conjunto e não recusa")]
    public async Task Publicar_SemDadosBasicosDaInscricao_RecopiaOConjuntoEPublica()
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processoId, Guid documentoId) = await SemearAsync();
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicarAsync(client, processoId, documentoId);

        resposta.IsSuccessStatusCode.Should().BeTrue(await resposta.Content.ReadAsStringAsync());
        await ConferirPublicadoComOConjuntoAsync(processoId);
    }

    private async Task ConferirPublicadoComOConjuntoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = (await escopo.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>().ObterComConfiguracaoAsync(processoId))!;

        processo.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Publicado);
        (await db.VersoesConfiguracao.AsNoTracking().AnyAsync(v => v.ProcessoSeletivoId == processoId)).Should().BeTrue();
        processo.DadosColetados.Select(static i => i.DadoCodigo).Should().Contain(ConjuntoBasicoDaInscricao.Dados);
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
