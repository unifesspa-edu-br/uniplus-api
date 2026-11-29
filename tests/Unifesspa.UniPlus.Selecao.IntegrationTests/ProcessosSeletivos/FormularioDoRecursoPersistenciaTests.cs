namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class FormularioDoRecursoPersistenciaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Formularios_NulosECodigoDeSessentaCaracteres_VoltamDasDuasTabelas()
    {
        (Guid fase, Guid etapa) = await GravarAsync(14);
        await AtualizarAsync(fase, etapa, null);
        await ConferirAsync(fase, etapa, null);
        string codigo = new('A', 60);
        await AtualizarAsync(fase, etapa, codigo);
        await ConferirAsync(fase, etapa, codigo);
    }

    [Fact]
    public async Task Formularios_FormatoInvalido_RestricoesRecusamNasDuasTabelas()
    {
        (Guid fase, Guid etapa) = await GravarAsync(15);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        Func<Task> atualizarFase = async () => await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.recursos_configurados_da_fase SET formulario_codigo = {"invalido"} WHERE id = {fase}");
        Func<Task> atualizarEtapa = async () => await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.recursos_configurados_da_etapa SET formulario_codigo = {"invalido"} WHERE id = {etapa}");
        (await atualizarFase.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        (await atualizarEtapa.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
    }

    private async Task<(Guid Fase, Guid Etapa)> GravarAsync(int variante)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivo processo = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico(variante);
        Guid fase = processo.CronogramaFases.Single(f => f.RegraRecurso is not null).RegraRecurso!.Id;
        Guid etapa = processo.Etapas.SelectMany(e => e.Recursos).First().Id;
        db.Set<ProcessoSeletivo>().Add(processo);
        await db.SaveChangesAsync();
        return (fase, etapa);
    }

    private async Task AtualizarAsync(Guid fase, Guid etapa, string? codigo)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.recursos_configurados_da_fase SET formulario_codigo = {codigo} WHERE id = {fase}");
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.recursos_configurados_da_etapa SET formulario_codigo = {codigo} WHERE id = {etapa}");
    }

    private async Task ConferirAsync(Guid fase, Guid etapa, string? codigo)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        RegraRecursoFase regra = await db.Set<RegraRecursoFase>().SingleAsync(r => r.Id == fase);
        RecursoDaEtapa recurso = await db.Set<RecursoDaEtapa>().SingleAsync(r => r.Id == etapa);
        regra.Parametros.FormularioCodigo?.Valor.Should().Be(codigo);
        recurso.Parametros.FormularioCodigo?.Valor.Should().Be(codigo);
    }
}
