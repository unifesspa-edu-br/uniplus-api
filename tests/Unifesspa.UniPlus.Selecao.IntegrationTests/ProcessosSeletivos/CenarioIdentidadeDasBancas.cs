namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioIdentidadeDasBancas(ProcessoSeletivoDbFixture fixture)
{
    internal static BancaDaEtapa Banca(string chave = "banca_etapa", Guid? id = null) =>
        BancaDaEtapa.Criar(ChaveLocal.Criar(chave).Value!, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista, Guid.CreateVersion7()), idDaBancaQueSubstitui: id);

    internal static EtapaProcesso Etapa(params BancaDaEtapa[] bancas)
    {
        EtapaProcesso etapa = NovaEtapaDeTitulos();
        etapa.DefinirBancas(bancas);
        return etapa;
    }

    internal static void SubstituirBancasDaEtapa(ProcessoSeletivo processo, params BancaDaEtapa[] bancas)
    {
        processo.Etapas.Single().DefinirBancas(bancas);
        processo.DefinirEtapas([.. processo.Etapas], new([])).IsSuccess.Should().BeTrue();
    }

    internal static FaseCronograma Fase(params BancaRequerida[] bancas) => FaseComChave("fase", bancas);

    internal static FaseCronograma FaseComChave(string chave, params BancaRequerida[] bancas) =>
        FaseCronogramaBuilder.Criar(chave, "ANALISE_DOCUMENTAL", bancas);

    internal static EtapaProcesso NovaEtapaDeTitulos() =>
        EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa("Prova de títulos", CaraterEtapa.Classificatoria,
                TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_TITULOS", "Prova de títulos", true, true, false, false).Value!, 1, null),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, null, null, null, null, null)).Value!;

    internal static ProcessoSeletivo NovoProcesso(string nome) => ProcessoSeletivo.Criar(
        $"{nome} {Guid.CreateVersion7()}", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria,
        Guid.CreateVersion7(), UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    internal static BancaRequerida BancaFase(string chave = "banca_fase") =>
        BancaRequerida.Criar(ChaveLocal.Criar(chave).Value!, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental, Guid.CreateVersion7()), []);

    internal async Task<Guid> GravarAsync()
    {
        ProcessoSeletivo processo = Novo();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        db.ProcessosSeletivos.Add(processo);
        await db.SaveChangesAsync();
        return processo.Id;
    }

    internal static ProcessoSeletivo Novo()
    {
        ProcessoSeletivo processo = NovoProcesso("Identidades");
        processo.DefinirCronogramaFases([Fase(BancaFase())], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([Etapa(Banca())], new([])).IsSuccess.Should().BeTrue();
        return processo;
    }

    internal static async Task<ProcessoSeletivo> CarregarAsync(UniPlusDbContext db, Guid id) =>
        await db.ProcessosSeletivos.Include(p => p.IdentidadesDasBancas)
            .ThenInclude(b => b.ItensDeConferencia).ThenInclude(i => i.Condicoes)
            .Include(p => p.CronogramaFases).ThenInclude(f => f.BancasRequeridas).ThenInclude(b => b.CandidatosAtendidos)
            .Include(p => p.CronogramaFases).ThenInclude(f => f.Produtos)
            .Include(p => p.Etapas).ThenInclude(e => e.Bancas).AsSplitQuery().SingleAsync(p => p.Id == id);

    internal async Task ConferirSemAlteracaoDasIdentidadesAsync(string nomeDoContador, Action<ProcessoSeletivo> alterar)
    {
        Guid id = await GravarAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        await InstalarContadorAsync((NpgsqlConnection)db.Database.GetDbConnection(), nomeDoContador);
        alterar(await CarregarAsync(db, id));
        await db.SaveChangesAsync();
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM {nomeDoContador}", (NpgsqlConnection)db.Database.GetDbConnection());
        ((long)(await comando.ExecuteScalarAsync())!).Should().Be(0);
        await transacao.RollbackAsync();
    }

    private static async Task InstalarContadorAsync(NpgsqlConnection conexao, string nomeDoContador)
    {
        await using NpgsqlCommand comando = new($"""
            CREATE TEMP TABLE {nomeDoContador} (operacao text) ON COMMIT DROP;
            CREATE FUNCTION selecao.fn_{nomeDoContador}() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN INSERT INTO {nomeDoContador} VALUES (TG_OP); RETURN NULL; END $$;
            CREATE TRIGGER {nomeDoContador} AFTER INSERT OR DELETE ON selecao.bancas
            FOR EACH ROW EXECUTE FUNCTION selecao.fn_{nomeDoContador}();
            """, conexao);
        await comando.ExecuteNonQueryAsync();
    }

    internal static async Task<ConexaoComTransacao> AbrirTransacaoAsync(string connectionString)
    {
        NpgsqlConnection conexao = new(connectionString);
        try
        {
            await conexao.OpenAsync();
            return new ConexaoComTransacao(conexao, await conexao.BeginTransactionAsync());
        }
        catch
        {
            await conexao.DisposeAsync();
            throw;
        }
    }

    internal static async Task ExecutarAsync(NpgsqlConnection conexao, string sql, Guid? processo = null)
    {
        await using NpgsqlCommand comando = new(sql, conexao);
        if (processo is not null)
            comando.Parameters.AddWithValue("processo", processo.Value);
        await comando.ExecuteNonQueryAsync();
    }
}
