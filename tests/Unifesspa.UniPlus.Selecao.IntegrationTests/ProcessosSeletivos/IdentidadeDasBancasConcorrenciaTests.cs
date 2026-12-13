namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed class IdentidadeDasBancasConcorrenciaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task EditarMesmoProcesso_SegundaEsperaELeIdentidadeDaPrimeira()
    {
        Guid id = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using UniPlusDbContext primeiro = fixture.CreateDbContext();
        await using UniPlusDbContext segundo = fixture.CreateDbContext();
        await using IDbContextTransaction primeiraTransacao = await primeiro.Database.BeginTransactionAsync();
        await using IDbContextTransaction segundaTransacao = await segundo.Database.BeginTransactionAsync();
        Guid nova = await AlterarEtapaAsync(primeiro, id);
        Task<ProcessoSeletivo?> espera = Repositorio(segundo).ObterParaMutacaoAsync(id);
        await AguardarBloqueioAsync(((NpgsqlConnection)segundo.Database.GetDbConnection()).ProcessID);
        espera.IsCompleted.Should().BeFalse();
        await primeiraTransacao.CommitAsync();
        await ConcluirSegundaEdicaoAsync(segundo, espera, nova);
        await segundaTransacao.CommitAsync();
    }

    [Fact]
    public async Task EditarProcessosDiferentes_MesmaChave_NaoEsperaOutraTrava()
    {
        CenarioIdentidadeDasBancas cenario = new(fixture);
        Guid primeiroProcessoId = await cenario.GravarAsync();
        Guid segundoProcessoId = await cenario.GravarAsync();
        await using UniPlusDbContext primeiro = fixture.CreateDbContext();
        await using UniPlusDbContext segundo = fixture.CreateDbContext();
        await using IDbContextTransaction primeiraTransacao = await primeiro.Database.BeginTransactionAsync();
        await using IDbContextTransaction segundaTransacao = await segundo.Database.BeginTransactionAsync();
        Guid banca1 = await AlterarEtapaAsync(primeiro, primeiroProcessoId);
        Guid banca2 = await AlterarEtapaAsync(segundo, segundoProcessoId).WaitAsync(TimeSpan.FromSeconds(5));
        banca1.Should().NotBe(banca2);
        await primeiraTransacao.CommitAsync();
        await segundaTransacao.CommitAsync();
    }

    private static async Task<Guid> AlterarEtapaAsync(UniPlusDbContext db, Guid id)
    {
        ProcessoSeletivo processo = (await Repositorio(db).ObterParaMutacaoAsync(id))!;
        BancaDaEtapa nova = CenarioIdentidadeDasBancas.Banca();
        CenarioIdentidadeDasBancas.SubstituirBancasDaEtapa(processo, nova);
        await db.SaveChangesAsync();
        return nova.Id;
    }

    private static async Task ConcluirSegundaEdicaoAsync(UniPlusDbContext db, Task<ProcessoSeletivo?> espera, Guid nova)
    {
        ProcessoSeletivo lido = (await espera.WaitAsync(TimeSpan.FromSeconds(15)))!;
        lido.IdentidadesDasBancas.Should().Contain(b => b.Id == nova);
        CenarioIdentidadeDasBancas.SubstituirBancasDaEtapa(lido, CenarioIdentidadeDasBancas.Banca());
        await db.SaveChangesAsync();
    }

    private async Task AguardarBloqueioAsync(int identificadorDoProcesso)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT wait_event_type = 'Lock' FROM pg_stat_activity WHERE pid = @pid", conexao);
        comando.Parameters.AddWithValue("pid", identificadorDoProcesso);
        for (int tentativa = 0; tentativa < 200; tentativa++)
        {
            if (await comando.ExecuteScalarAsync() is true) return;
            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }
        throw new TimeoutException("A segunda edição não entrou na espera pela trava.");
    }

    private static ProcessoSeletivoRepository Repositorio(UniPlusDbContext db) =>
        ProcessoSeletivoRepositoryDeTeste.Criar(db, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = TimeSpan.FromSeconds(15) }));
}
