namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class IdentidadeDasBancasGravacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Gravar_FaseEEtapa_IdentidadesCoincidemComDeclaracoes()
    {
        Guid id = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await db.Database.OpenConnectionAsync();
        long diferencas = await ConferenciaDeIdentidadesDasBancas.ContarAsync((NpgsqlConnection)db.Database.GetDbConnection(), id);
        diferencas.Should().Be(0);
        (await db.Set<IdentidadeDaBanca>().CountAsync(b => b.ProcessoSeletivoId == id)).Should().Be(2);
    }

    [Fact]
    public async Task RemoverFaseEEtapa_NaoDeixaIdentidades()
    {
        Guid id = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivo processo = await CenarioIdentidadeDasBancas.CarregarAsync(db, id);
        processo.DefinirCronogramaFases([CenarioIdentidadeDasBancas.FaseComChave("fase_substituta")], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([], new([])).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        (await db.Set<IdentidadeDaBanca>().CountAsync(b => b.ProcessoSeletivoId == id)).Should().Be(0);
    }

    [Fact]
    public async Task SubstituirBancaDaEtapa_MesmaChave_GravaNovaIdentidade()
    {
        Guid id = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivo processo = await CenarioIdentidadeDasBancas.CarregarAsync(db, id);
        Guid antiga = processo.Etapas.Single().Bancas.Single().Id;
        CenarioIdentidadeDasBancas.SubstituirBancasDaEtapa(processo, CenarioIdentidadeDasBancas.Banca());
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        (await db.Set<IdentidadeDaBanca>().AnyAsync(b => b.Id == antiga)).Should().BeFalse();
        (await db.Set<IdentidadeDaBanca>().CountAsync(b => b.ProcessoSeletivoId == id)).Should().Be(2);
    }

    [Fact]
    public async Task MesmaChave_EmProcessosDiferentes_PersisteNosDois()
    {
        CenarioIdentidadeDasBancas cenario = new(fixture);
        Guid primeiro = await cenario.GravarAsync();
        Guid segundo = await cenario.GravarAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        int total = await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM selecao.bancas
            WHERE processo_seletivo_id IN ({primeiro}, {segundo}) AND chave_local = 'banca_etapa'
            """).SingleAsync();
        total.Should().Be(2);
    }

    [Fact]
    public async Task ReaplicarEtapas_Iguais_NaoInsereNemRemoveIdentidades() =>
        await new CenarioIdentidadeDasBancas(fixture).ConferirSemAlteracaoDasIdentidadesAsync(
            "contagem_reaplicacao_bancas", processo => processo.DefinirEtapas([.. processo.Etapas], new([])).IsSuccess.Should().BeTrue());
}
