namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

public sealed class ProtecaoDaSubstituicaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Atualizacao_AlteraRegistroMesmoAntecipandoFim_Recusada()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio.AddDays(2));
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await AplicarProtecaoAsync(conexao);
        await using NpgsqlCommand comando = new("UPDATE selecao.substituicoes_na_banca SET encerrada_em = encerrada_em - interval '1 hour', registrada_em = registrada_em - interval '1 hour' WHERE banca_id = @banca", conexao);
        comando.Parameters.AddWithValue("banca", cenario.Banca.BancaId);
        Func<Task> atualizar = async () => await comando.ExecuteNonQueryAsync();
        (await atualizar.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23514");
        await transacao.RollbackAsync();
    }

    [Fact]
    public async Task Insercao_PeriodoVazio_Recusada()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await AplicarProtecaoAsync(conexao);
        await using NpgsqlCommand comando = CopiarSubstituicao(conexao, cenario, cenario.Presidencia.Id, cenario.VicePresidencia.Id, true);
        Func<Task> inserir = async () => await comando.ExecuteNonQueryAsync();
        (await inserir.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23514");
        await transacao.RollbackAsync();
    }

    [Fact]
    public async Task SubstituicaoFutura_Anulada_LiberaPeriodo()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await AplicarProtecaoAsync(conexao);
        await using NpgsqlCommand anular = new("UPDATE selecao.substituicoes_na_banca SET encerrada_em = iniciada_em WHERE banca_id = @banca", conexao);
        anular.Parameters.AddWithValue("banca", cenario.Banca.BancaId);
        (await anular.ExecuteNonQueryAsync()).Should().Be(1);
        await using NpgsqlCommand inserir = CopiarSubstituicao(conexao, cenario, cenario.Presidencia.Id, cenario.VicePresidencia.Id, false);
        (await inserir.ExecuteNonQueryAsync()).Should().Be(1);
        await transacao.RollbackAsync();
    }

    [Theory]
    [InlineData(true, "ex_substituicoes_na_banca_periodo")]
    [InlineData(false, "ex_substituicoes_na_banca_substituta_periodo")]
    public async Task Insercao_Sobreposicao_RecusaPelaRestricaoCorreta(bool mesmaSubstituida, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        Guid outra = await IncluirDesignacaoAsync(cenario);
        await cenario.SubstituirAsync(Inicio);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await AplicarProtecaoAsync(conexao);
        Guid substituida = mesmaSubstituida ? cenario.Presidencia.Id : outra;
        Guid substituta = mesmaSubstituida ? outra : cenario.VicePresidencia.Id;
        PostgresException erro = await CopiaRecusadaAsync(conexao, cenario, substituida, substituta);
        erro.SqlState.Should().Be("23P01");
        erro.ConstraintName.Should().Be(restricao);
        await transacao.RollbackAsync();
    }

    [Fact]
    public async Task Exclusao_SubstituicaoRegistrada_Recusada()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await AplicarProtecaoAsync(conexao);
        await using NpgsqlCommand comando = new("DELETE FROM selecao.substituicoes_na_banca WHERE banca_id = @banca", conexao);
        comando.Parameters.AddWithValue("banca", cenario.Banca.BancaId);
        Func<Task> excluir = async () => await comando.ExecuteNonQueryAsync();
        (await excluir.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23514");
        await transacao.RollbackAsync();
    }

    private static async Task<Guid> IncluirDesignacaoAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        DesignacaoNaBanca outra = DesignacaoNaBanca.Criar(cenario.Banca.BancaId, new PessoaDaBanca("emissor", "outra"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio);
        cenario.Contexto.Add(outra);
        await cenario.Contexto.SaveChangesAsync();
        return outra.Id;
    }

    private const string SqlDaCopiaDaSubstituicao = """
            INSERT INTO selecao.substituicoes_na_banca (id, banca_id, designacao_substituida_id, designacao_substituta_id,
                iniciada_em, encerrada_em, registrada_em, motivo_cifrado, registrada_por_emissor, registrada_por_conta_id, created_at, updated_at)
            SELECT @id, banca_id, @substituida, @substituta, iniciada_em, CASE WHEN @vazio THEN iniciada_em ELSE iniciada_em + interval '2 days' END,
                registrada_em, motivo_cifrado, registrada_por_emissor, registrada_por_conta_id, created_at, updated_at
            FROM selecao.substituicoes_na_banca WHERE banca_id = @banca
            """;

    private static async Task<PostgresException> CopiaRecusadaAsync(NpgsqlConnection conexao,
        CenarioDeDesignacaoParaAutorizacao cenario, Guid substituida, Guid substituta)
    {
        await using NpgsqlCommand comando = CopiarSubstituicao(conexao, cenario, substituida, substituta, false);
        return (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>()).Which;
    }

    private static NpgsqlCommand CopiarSubstituicao(NpgsqlConnection conexao, CenarioDeDesignacaoParaAutorizacao cenario,
        Guid substituida, Guid substituta, bool vazio)
    {
        NpgsqlCommand comando = new(SqlDaCopiaDaSubstituicao, conexao);
        comando.Parameters.AddWithValue("id", Guid.NewGuid());
        comando.Parameters.AddWithValue("banca", cenario.Banca.BancaId);
        comando.Parameters.AddWithValue("substituida", substituida);
        comando.Parameters.AddWithValue("substituta", substituta);
        comando.Parameters.AddWithValue("vazio", vazio);
        return comando;
    }

    private static async Task AplicarProtecaoAsync(NpgsqlConnection conexao)
    {
        const string recurso = "Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Scripts.013_protecao_das_substituicoes_na_banca.sql";
        await using Stream stream = typeof(SubstituicaoNaBancaConfiguration).Assembly.GetManifestResourceStream(recurso)!;
        using StreamReader leitor = new(stream);
        await using NpgsqlCommand comando = new(await leitor.ReadToEndAsync(), conexao);
        await comando.ExecuteNonQueryAsync();
    }
}
