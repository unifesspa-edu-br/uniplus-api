namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

using NpgsqlTypes;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

[Trait("Category", "Integration")]
public sealed class ConfirmacoesDaImportacaoDasNotasPersistenciaTests(ProcessoSeletivoDbFixture fixture)
    : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string Tabela = "confirmacoes_das_notas_do_enem";
    private static readonly DateTimeOffset Instante = CenarioDeDesignacaoParaAutorizacao.Inicio;

    [Fact(DisplayName = "A última confirmação é a mais recente da etapa, sem a de outra etapa")]
    public async Task ObterUltima_DuasNaEtapaEUmaEmOutra_TrazAMaisRecenteDaEtapa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid etapa = Guid.CreateVersion7();
        ConfirmacaoDaImportacaoDasNotas recente = await GravarAsync(cenario, etapa, Instante.AddDays(1), new string('a', 64));
        await GravarAsync(cenario, etapa, Instante, null);
        await GravarAsync(cenario, Guid.CreateVersion7(), Instante.AddDays(2), null);

        (await ObterUltimaAsync(cenario.ProcessoId, etapa)).Should().BeEquivalentTo(recente);
    }

    [Fact(DisplayName = "Etapa que nunca foi confirmada não tem última confirmação")]
    public async Task ObterUltima_EtapaSemConfirmacao_Nulo() =>
        (await ObterUltimaAsync(Guid.CreateVersion7(), Guid.CreateVersion7())).Should().BeNull();

    [Theory(DisplayName = "O banco recusa alterar, apagar ou esvaziar a tabela, e a linha continua lá")]
    [InlineData("UPDATE selecao.confirmacoes_das_notas_do_enem SET id = id")]
    [InlineData("DELETE FROM selecao.confirmacoes_das_notas_do_enem")]
    [InlineData("TRUNCATE selecao.confirmacoes_das_notas_do_enem")]
    public async Task Alterar_ConfirmacaoRegistrada_RecusaEMantemALinha(string sql)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = (await GravarAsync(cenario, Guid.CreateVersion7(), Instante, null)).Id;
        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        await using NpgsqlCommand comando = new(sql, conexao);

        PostgresException erro = (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>()).Which;

        (erro.SqlState, erro.TableName).Should().Be((PostgresErrorCodes.CheckViolation, Tabela));
        (await ContarAsync(conexao, id)).Should().Be(1);
    }

    [Theory(DisplayName = "O banco recusa a linha que viola uma restrição, pelo nome dela")]
    [InlineData("""{"resumo_das_entradas": "ABC"}""", "ck_confirmacoes_das_notas_do_enem_resumo")]
    [InlineData("{}", "pk_confirmacoes_das_notas_do_enem")]
    [InlineData("""{"id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "ux_confirmacoes_das_notas_do_enem_etapa")]
    public async Task Inserir_CopiaQueViolaRestricao_RecusaPeloNome(string mudancas, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = (await GravarAsync(cenario, Guid.CreateVersion7(), Instante, null)).Id;

        await ExigirRecusaDaCopiaAsync(id, mudancas, restricao);
    }

    [Theory(DisplayName = "O banco recusa a versão da configuração e a banca de outro processo")]
    [InlineData("versao_configuracao_id", "fk_confirmacoes_das_notas_do_enem_versao")]
    [InlineData("banca_id", "fk_confirmacoes_das_notas_do_enem_banca")]
    public async Task Inserir_VinculoDeOutroProcesso_RecusaPeloNome(string coluna, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = (await GravarAsync(cenario, Guid.CreateVersion7(), Instante, null)).Id;
        Guid alheio = coluna == "banca_id" ? outro.Banca.BancaId : outro.VersaoId;

        await ExigirRecusaDaCopiaAsync(id,
            $$"""{"id": "{{Guid.CreateVersion7()}}", "etapa_processo_id": "{{Guid.CreateVersion7()}}", "{{coluna}}": "{{alheio}}"}""",
            restricao);
    }

    private static async Task<ConfirmacaoDaImportacaoDasNotas> GravarAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, Guid etapa, DateTimeOffset instante, string? resumo)
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = ConfirmacaoDaImportacaoDasNotas.Registrar(cenario.ProcessoId, etapa,
            new(Guid.CreateVersion7(), cenario.VersaoId, cenario.Banca.BancaId), new("conta-ficticia", "Servidora de Teste", instante), resumo);
        new ConfirmacoesDaImportacaoDasNotasRepository(cenario.Contexto).Adicionar(confirmacao);
        await cenario.Contexto.SaveChangesAsync();
        return confirmacao;
    }

    private async Task<ConfirmacaoDaImportacaoDasNotas?> ObterUltimaAsync(Guid processo, Guid etapa)
    {
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        return await new ConfirmacoesDaImportacaoDasNotasRepository(leitura).ObterUltimaDaEtapaAsync(processo, etapa);
    }

    private static async Task<long> ContarAsync(NpgsqlConnection conexao, Guid id)
    {
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM selecao.{Tabela} WHERE id = @id", conexao);
        comando.Parameters.AddWithValue("id", id);
        return (long)(await comando.ExecuteScalarAsync() ?? throw new InvalidOperationException("Contagem ausente."));
    }

    private async Task<NpgsqlConnection> AbrirConexaoAsync()
    {
        NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        return conexao;
    }

    private async Task ExigirRecusaDaCopiaAsync(Guid id, string mudancas, string restricao)
    {
        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        await using NpgsqlCommand comando = new($"""
            INSERT INTO selecao.{Tabela}
            SELECT (jsonb_populate_record(gravada, @mudancas)).* FROM selecao.{Tabela} AS gravada WHERE id = @id
            """, conexao);
        comando.Parameters.AddWithValue("id", id);
        comando.Parameters.AddWithValue("mudancas", NpgsqlDbType.Jsonb, mudancas);

        (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be(restricao);
    }
}
