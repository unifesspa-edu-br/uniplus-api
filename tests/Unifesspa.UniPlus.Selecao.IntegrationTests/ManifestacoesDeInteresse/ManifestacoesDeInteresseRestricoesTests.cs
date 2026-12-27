namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ManifestacoesDeInteresse;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

[Trait("Category", "Integration")]
public sealed class ManifestacoesDeInteresseRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory(DisplayName = "Prazo e confirmação gravados não se alteram nem se apagam")]
    [InlineData("UPDATE selecao.prazos_manifestacao_interesse SET fim = fim")]
    [InlineData("DELETE FROM selecao.prazos_manifestacao_interesse")]
    [InlineData("TRUNCATE selecao.prazos_manifestacao_interesse CASCADE")]
    [InlineData("UPDATE selecao.manifestacoes_de_interesse SET confirmada_em = confirmada_em")]
    [InlineData("DELETE FROM selecao.manifestacoes_de_interesse")]
    [InlineData("TRUNCATE selecao.manifestacoes_de_interesse")]
    public async Task Alterar_RegistroGravado_Recusa(string sql)
    {
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        await cenario.ConfirmarAsync(await cenario.DefinirPrazoAsync(1));

        (await RecusaAsync(sql, Guid.Empty)).SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
    }

    [Theory(DisplayName = "O banco recusa o prazo que repete o primeiro da chamada, troca de chamada ou tem dado inválido")]
    [InlineData("numero_da_chamada", "fim", "NULL", "ux_prazos_manifestacao_interesse_primeiro")]
    [InlineData("numero_da_chamada + 1", "fim", "id", "fk_prazos_manifestacao_interesse_anterior")]
    [InlineData("numero_da_chamada", "fim", "@novo", "ck_prazos_manifestacao_interesse_substitui")]
    [InlineData("numero_da_chamada", "inicio", "id", "ck_prazos_manifestacao_interesse_periodo")]
    [InlineData("0", "fim", "NULL", "ck_prazos_manifestacao_interesse_chamada")]
    public async Task InserirPrazo_QueViolaRestricao_RecusaPeloNome(string chamada, string fim, string anterior, string restricao)
    {
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        PrazoDaManifestacaoDeInteresse prazo = await cenario.DefinirPrazoAsync(1);

        (await RecusaAsync(CopiaDoPrazo(chamada, fim, anterior), prazo.Id)).ConstraintName.Should().Be(restricao);
    }

    [Fact(DisplayName = "Um prazo só pode ser substituído uma vez")]
    public async Task InserirPrazo_SegundaSubstituicaoDoMesmoPrazo_Recusa()
    {
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        PrazoDaManifestacaoDeInteresse prazo = await cenario.DefinirPrazoAsync(1);
        await cenario.AdiarAsync(prazo, dias: 1);

        (await RecusaAsync(CopiaDoPrazo("numero_da_chamada", "fim", "id"), prazo.Id))
            .ConstraintName.Should().Be("ux_prazos_manifestacao_interesse_substitui");
    }

    [Theory(DisplayName = "O banco recusa a segunda confirmação da inscrição na chamada e a que não combina com o prazo ou com a inscrição")]
    [InlineData("inscricao_id", "numero_da_chamada", "ux_manifestacoes_de_interesse_inscricao_chamada")]
    [InlineData("inscricao_id", "numero_da_chamada + 1", "fk_manifestacoes_de_interesse_prazo")]
    [InlineData("gen_random_uuid()", "numero_da_chamada", "fk_manifestacoes_de_interesse_inscricao")]
    [InlineData("inscricao_id", "0", "ck_manifestacoes_de_interesse_chamada")]
    public async Task InserirConfirmacao_QueViolaRestricao_RecusaPeloNome(string inscricao, string chamada, string restricao)
    {
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        ManifestacaoDeInteresseRecebida confirmacao = await cenario.ConfirmarAsync(await cenario.DefinirPrazoAsync(1));

        (await RecusaAsync(CopiaDaConfirmacao(inscricao, chamada), confirmacao.Id)).ConstraintName.Should().Be(restricao);
    }

    private static string CopiaDoPrazo(string chamada, string fim, string anterior) => $"""
        INSERT INTO selecao.prazos_manifestacao_interesse (id, processo_seletivo_id, versao_configuracao_id, fase_chave, numero_da_chamada,
            inicio, fim, definido_por_conta, definido_em, substitui_id)
        SELECT @novo, processo_seletivo_id, versao_configuracao_id, fase_chave, {chamada}, inicio, {fim}, definido_por_conta, definido_em, {anterior}
        FROM selecao.prazos_manifestacao_interesse WHERE id = @id
        """;

    private static string CopiaDaConfirmacao(string inscricao, string chamada) => $"""
        INSERT INTO selecao.manifestacoes_de_interesse (id, processo_seletivo_id, inscricao_id, prazo_id, numero_da_chamada,
            confirmada_por_conta, confirmada_em)
        SELECT @novo, processo_seletivo_id, {inscricao}, prazo_id, {chamada}, confirmada_por_conta, confirmada_em
        FROM selecao.manifestacoes_de_interesse WHERE id = @id
        """;

    private async Task<PostgresException> RecusaAsync(string sql, Guid id)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("id", id);
        comando.Parameters.AddWithValue("novo", Guid.CreateVersion7());
        return (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>()).Which;
    }
}
