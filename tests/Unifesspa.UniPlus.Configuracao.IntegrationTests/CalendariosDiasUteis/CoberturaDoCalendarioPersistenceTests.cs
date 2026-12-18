namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.CalendariosDiasUteis;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class CoberturaDoCalendarioPersistenceTests
{
    private readonly ConfiguracaoDbFixture _fixture;

    public CoberturaDoCalendarioPersistenceTests(ConfiguracaoDbFixture fixture) => _fixture = fixture;

    [Theory]
    [InlineData(null, "2026-12-31", false)]
    [InlineData("2026-01-01", null, false)]
    [InlineData("2026-12-31", "2026-01-01", false)]
    [InlineData(null, null, true)]
    [InlineData("2026-01-01", "2026-12-31", true)]
    public async Task Check_ParDeDatas_AplicaRegra(string? inicioTexto, string? fimTexto, bool aceito)
    {
        DateOnly? inicio = inicioTexto is null ? null : DateOnly.ParseExact(inicioTexto, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        DateOnly? fim = fimTexto is null ? null : DateOnly.ParseExact(fimTexto, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        CalendarioDiasUteis calendario = CriarCalendario();
        await using UniPlusDbContext contexto = _fixture.CreateDbContext("admin");
        contexto.CalendariosDiasUteis.Add(calendario);
        await contexto.SaveChangesAsync();
        Func<Task> alterar = async () => await contexto.Database.ExecuteSqlAsync($"UPDATE configuracao.calendarios_de_dias_uteis SET inicio_da_cobertura = {inicio}, fim_da_cobertura = {fim} WHERE id = {calendario.Id}");
        await ConferirAlteracao(alterar, aceito);
    }

    private static async Task ConferirAlteracao(Func<Task> alterar, bool aceito)
    {
        if (aceito)
        {
            await alterar();
        }
        else
        {
            PostgresException erro = (await alterar.Should().ThrowAsync<PostgresException>()).Which;
            erro.SqlState.Should().Be("23514");
            erro.ConstraintName.Should().Be("ck_calendarios_de_dias_uteis_cobertura_completa_e_ordenada");
        }
    }

    private static CalendarioDiasUteis CriarCalendario() => CalendarioDiasUteis.Criar(
        $"cal-{Guid.NewGuid():N}"[..20], new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31),
        [new DiaNaoUtilCriacao("NACIONAL", null, null, null, new DateOnly(2026, 4, 21), "Feriado")]).ValorEsperado();
}
