namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeVersaoVigentePersistida;

[Collection(VersaoVigentePersistenciaColecao.Nome)]
public sealed class VersaoPorAtoCriadorPersistenciaTests
{
    private readonly CenarioDeVersaoVigentePersistida _cenario;

    public VersaoPorAtoCriadorPersistenciaTests(ProcessoSeletivoDbFixture fixture)
    {
        _cenario = new CenarioDeVersaoVigentePersistida(fixture);
    }

    [Fact]
    public async Task ObterVersaoPorAtoCriador_AtosDistintos_RetornaVersaoCorrespondente()
    {
        RelogioManualDaVigencia clock = new(T0);
        (_, VersaoConfiguracao primeira, VersaoConfiguracao segunda) = await _cenario.PublicarERetificarAsync(
            nameof(ObterVersaoPorAtoCriador_AtosDistintos_RetornaVersaoCorrespondente), clock, TimeSpan.FromDays(1));
        await using UniPlusDbContext context = _cenario.CriarDbContext();
        ProcessoSeletivoRepository repository = ProcessoSeletivoRepositoryDeTeste.Criar(context);

        (await repository.ObterVersaoPorAtoCriadorAsync(primeira.AtoCriadorId))!.Id.Should().Be(primeira.Id);
        (await repository.ObterVersaoPorAtoCriadorAsync(segunda.AtoCriadorId))!.Id.Should().Be(segunda.Id);
        (await repository.ObterVersaoPorAtoCriadorAsync(Guid.CreateVersion7())).Should().BeNull();
    }

    [Fact]
    public async Task ObterVersaoPorAtoCriador_ProcessoExcluido_RetornaNull()
    {
        RelogioManualDaVigencia clock = new(T0);
        (Guid processoId, VersaoConfiguracao primeira, _) = await _cenario.PublicarERetificarAsync(
            nameof(ObterVersaoPorAtoCriador_ProcessoExcluido_RetornaNull), clock, TimeSpan.FromDays(1));
        await using (UniPlusDbContext escrita = _cenario.CriarDbContext())
        {
            ProcessoSeletivo processo = await escrita.ProcessosSeletivos.SingleAsync(p => p.Id == processoId);
            processo.MarkAsDeleted("integration-test-user", T0.AddDays(3));
            await escrita.SaveChangesAsync();
        }

        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        ProcessoSeletivoRepository repository = ProcessoSeletivoRepositoryDeTeste.Criar(leitura);

        (await repository.ObterVersaoPorAtoCriadorAsync(primeira.AtoCriadorId)).Should().BeNull();
    }
}
