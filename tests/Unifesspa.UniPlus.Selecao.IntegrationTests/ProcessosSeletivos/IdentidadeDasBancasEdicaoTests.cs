namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IdentidadeDasBancasEdicaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task NascerDoDocumento_Adicionar_GravaGrafoEIdentidades()
    {
        ProcessoSeletivo modelo = CenarioIdentidadeDasBancas.Novo();
        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(Guid.CreateVersion7(), Guid.CreateVersion7(), modelo.Declaracao());
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await ProcessoSeletivoRepositoryDeTeste.Criar(db).AdicionarAsync(processo, CancellationToken.None);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        ProcessoSeletivo lido = await CenarioIdentidadeDasBancas.CarregarAsync(db, processo.Id);
        lido.IdentidadesDasBancas.Select(b => b.Id).Should().BeEquivalentTo([
            lido.CronogramaFases.Single().BancasRequeridas.Single().Id, lido.Etapas.Single().Bancas.Single().Id]);
        await db.Database.OpenConnectionAsync();
        (await ConferenciaDeIdentidadesDasBancas.ContarAsync((NpgsqlConnection)db.Database.GetDbConnection(), processo.Id)).Should().Be(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetirarBanca_ConservaFaseEEtapaERemoveIdentidade(bool fase)
    {
        Guid id = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivo processo = await CenarioIdentidadeDasBancas.CarregarAsync(db, id);
        Guid removida = RetirarBanca(processo, fase);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        ProcessoSeletivo lido = await CenarioIdentidadeDasBancas.CarregarAsync(db, id);
        lido.CronogramaFases.Should().ContainSingle();
        lido.Etapas.Should().ContainSingle();
        lido.IdentidadesDasBancas.Should().ContainSingle().Which.Id.Should().NotBe(removida);
    }

    private static Guid RetirarBanca(ProcessoSeletivo processo, bool fase)
    {
        if (fase)
        {
            Guid daFase = processo.CronogramaFases.Single().BancasRequeridas.Single().Id;
            processo.DefinirCronogramaFases([CenarioIdentidadeDasBancas.Fase()], [], new([])).IsSuccess.Should().BeTrue();
            return daFase;
        }

        Guid daEtapa = processo.Etapas.Single().Bancas.Single().Id;
        CenarioIdentidadeDasBancas.SubstituirBancasDaEtapa(processo);
        return daEtapa;
    }

    [Fact]
    public async Task MoverChaveDaFaseParaEtapa_NaMesmaGravacao_SubstituiIdentidade()
    {
        Guid id = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivo processo = await CenarioIdentidadeDasBancas.CarregarAsync(db, id);
        Guid antiga = processo.CronogramaFases.Single().BancasRequeridas.Single().Id;
        processo.DefinirCronogramaFases([CenarioIdentidadeDasBancas.Fase()], [], new([])).IsSuccess.Should().BeTrue();
        CenarioIdentidadeDasBancas.SubstituirBancasDaEtapa(processo, CenarioIdentidadeDasBancas.Banca("banca_fase"));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        ProcessoSeletivo lido = await CenarioIdentidadeDasBancas.CarregarAsync(db, id);
        lido.IdentidadesDasBancas.Should().ContainSingle().Which.Id.Should().NotBe(antiga);
        lido.Etapas.Single().Bancas.Single().Id.Should().Be(lido.IdentidadesDasBancas.Single().Id);
    }

    [Fact]
    public async Task EditarFormulario_NaoInsereNemRemoveBancas() =>
        await new CenarioIdentidadeDasBancas(fixture).ConferirSemAlteracaoDasIdentidadesAsync(
            "contagem_edicao_bancas", processo => { FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo); });
}
