namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeRetificacaoPersistida;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeVersaoVigentePersistida;

[Collection(VersaoVigentePersistenciaColecao.Nome)]
public sealed class VersaoAtualPersistenciaTests(ProcessoSeletivoDbFixture fixture)
{
    [Fact]
    public async Task ObterVersaoAtual_ComRetificacao_RetornaMaiorNumero()
    {
        CenarioDeVersaoVigentePersistida cenario = new(fixture);
        RelogioManualDaVigencia relogio = new(T0);
        (Guid processoId, _, VersaoConfiguracao retificada) = await cenario.PublicarERetificarAsync(
            nameof(ObterVersaoAtual_ComRetificacao_RetornaMaiorNumero), relogio, TimeSpan.FromDays(1));
        await using UniPlusDbContext context = cenario.CriarDbContext();
        ProcessoSeletivoRepository repository = ProcessoSeletivoRepositoryDeTeste.Criar(context);
        VersaoConfiguracao? atual = await repository.ObterVersaoAtualAsync(processoId, CancellationToken.None);
        atual!.Id.Should().Be(retificada.Id);
        atual.NumeroVersao.Should().Be(2);
    }

    [Fact]
    public async Task ObterVersaoAtual_ProcessoExcluido_RetornaNull()
    {
        CenarioDeVersaoVigentePersistida cenario = new(fixture);
        RelogioManualDaVigencia relogio = new(T0);
        (Guid processoId, _, _) = await cenario.PublicarERetificarAsync(
            nameof(ObterVersaoAtual_ProcessoExcluido_RetornaNull), relogio, TimeSpan.FromDays(1));

        await ExcluirProcessoAsync(cenario, processoId);

        await using UniPlusDbContext leitura = cenario.CriarDbContext();
        ProcessoSeletivoRepository repository = ProcessoSeletivoRepositoryDeTeste.Criar(leitura);
        (await repository.ObterVersaoAtualAsync(processoId, CancellationToken.None)).Should().BeNull();
    }

    private static async Task ExcluirProcessoAsync(CenarioDeVersaoVigentePersistida cenario, Guid processoId)
    {
        await using UniPlusDbContext context = cenario.CriarDbContext();
        ProcessoSeletivo processo = await context.Set<ProcessoSeletivo>().SingleAsync(p => p.Id == processoId, CancellationToken.None);
        processo.MarkAsDeleted("integration-test-user", T0.AddDays(3));
        await context.SaveChangesAsync(CancellationToken.None);
    }
}
