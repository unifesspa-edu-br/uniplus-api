namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class FormaDeAberturaDoRecursoPersistenciaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task FormaDeAbertura_ResultadoPorBanca_VoltaDoBancoNasDuasTabelas()
    {
        (Guid fase, Guid etapa) = await GravarAsync(1, FormaDeAberturaDoRecurso.ResultadoPorBanca);
        await ConferirAsync(fase, etapa, FormaDeAberturaDoRecurso.ResultadoPorBanca);
    }

    [Fact]
    public async Task FormaDeAbertura_ResultadoPreliminarConsolidado_VoltaDoBancoNasDuasTabelas()
    {
        (Guid fase, Guid etapa) = await GravarAsync(2, FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
        await ConferirAsync(fase, etapa, FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
    }

    [Fact]
    public async Task FormaDeAbertura_CodigoDesconhecidoRecusadoENuloAceito_NasDuasTabelas()
    {
        (Guid fase, Guid etapa) = await GravarAsync(3, FormaDeAberturaDoRecurso.ResultadoPorBanca);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        Func<Task> atualizarFase = async () => await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.recursos_configurados_da_fase SET forma_de_abertura_do_recurso = {"OUTRA_FORMA"} WHERE id = {fase}");
        Func<Task> atualizarEtapa = async () => await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.recursos_configurados_da_etapa SET forma_de_abertura_do_recurso = {"OUTRA_FORMA"} WHERE id = {etapa}");
        PostgresException erroDaFase = (await atualizarFase.Should().ThrowAsync<PostgresException>()).Which;
        PostgresException erroDaEtapa = (await atualizarEtapa.Should().ThrowAsync<PostgresException>()).Which;
        erroDaFase.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        erroDaFase.ConstraintName.Should().Be("ck_recursos_configurados_da_fase_forma_de_abertura_do_recurso");
        erroDaEtapa.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        erroDaEtapa.ConstraintName.Should().Be("ck_recursos_configurados_da_etapa_forma_de_abertura_do_recurso");
        await DefinirFormaNulaAsync(db, fase, etapa);
        await ConferirAsync(fase, etapa, null);
    }

    private async Task<(Guid Fase, Guid Etapa)> GravarAsync(int variante, FormaDeAberturaDoRecurso forma)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivo processo = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico(variante);
        RegraRecursoFase fase = processo.CronogramaFases.Single(f => f.RegraRecurso is not null).RegraRecurso!;
        RecursoDaEtapa etapa = processo.Etapas.SelectMany(e => e.Recursos).First();
        db.Set<ProcessoSeletivo>().Add(processo);
        db.Entry(fase).Reference(r => r.Parametros).TargetEntry!.Property(p => p.FormaDeAbertura).CurrentValue = forma;
        db.Entry(etapa).Reference(r => r.Parametros).TargetEntry!.Property(p => p.FormaDeAbertura).CurrentValue = forma;
        await db.SaveChangesAsync();
        return (fase.Id, etapa.Id);
    }

    private static async Task DefinirFormaNulaAsync(UniPlusDbContext db, Guid fase, Guid etapa)
    {
        string? forma = null;
        (await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.recursos_configurados_da_fase SET forma_de_abertura_do_recurso = {forma} WHERE id = {fase}")).Should().Be(1);
        (await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.recursos_configurados_da_etapa SET forma_de_abertura_do_recurso = {forma} WHERE id = {etapa}")).Should().Be(1);
    }

    private async Task ConferirAsync(Guid fase, Guid etapa, FormaDeAberturaDoRecurso? forma)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        RegraRecursoFase regra = await db.Set<RegraRecursoFase>().SingleAsync(r => r.Id == fase);
        RecursoDaEtapa recurso = await db.Set<RecursoDaEtapa>().SingleAsync(r => r.Id == etapa);
        regra.Parametros.FormaDeAbertura.Should().Be(forma);
        recurso.Parametros.FormaDeAbertura.Should().Be(forma);
    }
}
