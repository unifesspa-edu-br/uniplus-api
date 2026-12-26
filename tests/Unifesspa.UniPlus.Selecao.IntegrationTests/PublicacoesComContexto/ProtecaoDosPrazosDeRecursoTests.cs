namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Npgsql;

/// <summary>O banco só aceita incluir prazo de recurso: um por ato, com a versão do mesmo processo e os instantes em ordem.</summary>
public sealed class ProtecaoDosPrazosDeRecursoTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    private const string EmOrdem = "now(), now() + interval '1 hour', now() + interval '2 days'";

    [Theory(DisplayName = "O prazo gravado não é alterado, apagado nem esvaziado")]
    [InlineData("UPDATE selecao.prazos_de_recurso SET fim_exclusivo = fim_exclusivo + interval '1 day'")]
    [InlineData("DELETE FROM selecao.prazos_de_recurso")]
    [InlineData("TRUNCATE selecao.prazos_de_recurso CASCADE")]
    public async Task PrazoGravado_NaoMuda(string comando)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        (CenarioDasPublicacoesComContexto cenario, Guid ato) = await ComAtoAsync(conexao);
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, Inserir(cenario, ato, cenario.Versao, EmOrdem));

        PostgresException erro = await RecusaAsync(conexao, comando);

        erro.SqlState.Should().Be("23514");
        erro.MessageText.Should().Be("A tabela prazos_de_recurso é protegida contra esta operação.");
        (await cenario.ContarAsync(conexao, "prazos_de_recurso")).Should().Be(1);
    }

    [Fact(DisplayName = "O ato abre um só prazo")]
    public async Task SegundoPrazoDoMesmoAto_Recusado()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        (CenarioDasPublicacoesComContexto cenario, Guid ato) = await ComAtoAsync(conexao);
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, Inserir(cenario, ato, cenario.Versao, EmOrdem));

        (await RecusaAsync(conexao, Inserir(cenario, ato, cenario.Versao, EmOrdem))).ConstraintName.Should().Be("ux_prazos_de_recurso_ato");
    }

    [Fact(DisplayName = "A versão de outro processo não rege o prazo")]
    public async Task VersaoDeOutroProcesso_Recusada()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        (CenarioDasPublicacoesComContexto cenario, Guid ato) = await ComAtoAsync(conexao);
        (CenarioDasPublicacoesComContexto outro, _) = await ComAtoAsync(conexao);

        (await RecusaAsync(conexao, Inserir(cenario, ato, outro.Versao, EmOrdem))).ConstraintName.Should().Be("fk_prazos_de_recurso_versao_processo");
    }

    [Theory(DisplayName = "A admissão não começa depois da contagem, e a contagem começa antes do fim")]
    [InlineData("now() + interval '1 hour', now(), now() + interval '2 days'")]
    [InlineData("now(), now() + interval '1 hour', now() + interval '1 hour'")]
    public async Task InstantesForaDeOrdem_Recusados(string instantes)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        (CenarioDasPublicacoesComContexto cenario, Guid ato) = await ComAtoAsync(conexao);

        (await RecusaAsync(conexao, Inserir(cenario, ato, cenario.Versao, instantes))).ConstraintName.Should().Be("ck_prazos_de_recurso_periodo");
    }

    private static async Task<(CenarioDasPublicacoesComContexto Cenario, Guid Ato)> ComAtoAsync(NpgsqlConnection conexao)
    {
        CenarioDasPublicacoesComContexto cenario = new();
        Guid ato = Guid.NewGuid();
        await cenario.PrepararAsync(conexao);
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(ato));

        return (cenario, ato);
    }

    private static string Inserir(CenarioDasPublicacoesComContexto cenario, Guid ato, Guid versao, string instantes) => $"""
        INSERT INTO selecao.prazos_de_recurso
            (id, processo_seletivo_id, ato_id, versao_configuracao_id, inicio_da_admissao, inicio_da_contagem, fim_exclusivo)
        VALUES ('{Guid.NewGuid()}', '{cenario.Processo}', '{ato}', '{versao}', {instantes});
        """;

    private static async Task<PostgresException> RecusaAsync(NpgsqlConnection conexao, string comando)
    {
        Func<Task> executar = () => CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, comando);

        return (await executar.Should().ThrowAsync<PostgresException>()).Which;
    }
}
