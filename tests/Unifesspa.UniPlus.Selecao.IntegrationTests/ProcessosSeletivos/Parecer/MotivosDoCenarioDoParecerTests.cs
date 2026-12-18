namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

[Collection(CascadingCollection.Name)]
public sealed class MotivosDoCenarioDoParecerTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Criar_CenarioDoParecer_SelecionaMotivosNaVersaoVigente()
    {
        await using CenarioDoParecerDaBanca cenario = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        await using UniPlusDbContext db = CriarContexto();
        VersaoConfiguracao? versao = await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterVersaoVigenteAsync(cenario.ProcessoId, DateTimeOffset.UtcNow, CancellationToken.None);
        versao.Should().NotBeNull();
        Guid fase = await db.FasesCronograma.Where(f => f.Id == cenario.FaseId).Select(f => f.TipoFaseOrigemId).SingleAsync();
        IReadOnlyList<MotivoDeDecisaoDoProcesso>? escolhas = await new MotivoDeDecisaoDoProcessoRepository(db).ListarDaVersaoPublicadaAsync(cenario.ProcessoId, versao!.NumeroVersao);
        await ConferirAsync(db, escolhas!, fase, cenario.MotivoDesfavoravelId, SentidoDoMotivo.Desfavoravel);
        await ConferirAsync(db, escolhas!, fase, cenario.MotivoFavoravelId, SentidoDoMotivo.Favoravel);
    }

    private static async Task ConferirAsync(UniPlusDbContext db, IReadOnlyList<MotivoDeDecisaoDoProcesso> escolhas, Guid fase, Guid id, SentidoDoMotivo sentido)
    {
        MotivoDeDecisao motivo = await db.MotivosDeDecisao.SingleAsync(m => m.Id == id);
        motivo.Sentido.Should().Be(sentido);
        escolhas.Should().ContainSingle(m => m.MotivoDeDecisaoOrigemId == id && m.Sentido == sentido &&
            m.Tipo == TipoMotivoDeDecisao.HomologacaoDasInscricoes && m.Lugar == LugarDaDecisao.DaFase(fase));
    }

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }
}
