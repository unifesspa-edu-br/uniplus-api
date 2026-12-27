namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>O banco só aceita incluir recurso, e só com a inscrição, o prazo e as decisões do mesmo processo.</summary>
[Trait("Category", "Integration")]
public sealed class ProtecaoDoRecursoGravadoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Theory(DisplayName = "O recurso, as decisões e as versões gravados não são alterados, apagados nem esvaziados")]
    [InlineData("recursos_apresentados", "UPDATE selecao.recursos_apresentados SET apresentado_em = now()")]
    [InlineData("recursos_apresentados", "DELETE FROM selecao.recursos_apresentados")]
    [InlineData("recursos_apresentados", "TRUNCATE selecao.recursos_apresentados CASCADE")]
    [InlineData("decisoes_recorridas", "UPDATE selecao.decisoes_recorridas SET versao_em_que_entrou = 2")]
    [InlineData("decisoes_recorridas", "DELETE FROM selecao.decisoes_recorridas")]
    [InlineData("decisoes_recorridas", "TRUNCATE selecao.decisoes_recorridas CASCADE")]
    [InlineData("versoes_do_recurso", "UPDATE selecao.versoes_do_recurso SET numero = 9")]
    [InlineData("versoes_do_recurso", "DELETE FROM selecao.versoes_do_recurso")]
    [InlineData("versoes_do_recurso", "TRUNCATE selecao.versoes_do_recurso CASCADE")]
    public async Task Gravado_NaoMuda(string tabela, string comando)
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        await cenario.GravarAsync();

        PostgresException erro = await cenario.RecusaAsync(comando);

        erro.SqlState.Should().Be("23514");
        erro.MessageText.Should().Be($"A tabela {tabela} é protegida contra esta operação.");
    }

    [Fact(DisplayName = "O prazo de outro processo não recebe o recurso da inscrição")]
    public async Task PrazoDeOutroProcesso_Recusado()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        CenarioDoRecursoGravado outro = await CenarioDoRecursoGravado.CriarAsync(fixture);

        (await cenario.RecusaAsync(InserirRecurso(cenario, cenario.Prazo.ProcessoSeletivoId, cenario.Inscricao.Id, outro.Prazo.Id)))
            .ConstraintName.Should().Be("fk_recursos_apresentados_prazo");
    }

    [Fact(DisplayName = "A inscrição de outro processo não recorre neste")]
    public async Task InscricaoDeOutroProcesso_Recusada()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        CenarioDoRecursoGravado outro = await CenarioDoRecursoGravado.CriarAsync(fixture);

        (await cenario.RecusaAsync(InserirRecurso(cenario, cenario.Prazo.ProcessoSeletivoId, outro.Inscricao.Id, cenario.Prazo.Id)))
            .ConstraintName.Should().Be("fk_recursos_apresentados_inscricao");
    }

    [Fact(DisplayName = "A mesma decisão não entra duas vezes no recurso, mesmo com as colunas facultativas vazias")]
    public async Task DecisaoRepetida_Recusada()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        RecursoApresentado gravado = await cenario.GravarAsync();
        string fase = $"'{CenarioDoRecursoGravado.Classificacao.Lugar.TipoFaseOrigemId}'";

        (await cenario.RecusaAsync(InserirDecisao(gravado, fase, "NULL", "NULL", 2)))
            .ConstraintName.Should().Be("ux_decisoes_recorridas_recurso_decisao");
    }

    [Theory(DisplayName = "A decisão é de uma fase ou de uma etapa, e o alvo tem tipo e valor")]
    [InlineData("NULL", "NULL", "NULL", 1, "ck_decisoes_recorridas_lugar")]
    [InlineData("gen_random_uuid()", "gen_random_uuid()", "NULL", 1, "ck_decisoes_recorridas_lugar")]
    [InlineData("gen_random_uuid()", "NULL", "'REDACAO'", 1, "ck_decisoes_recorridas_alvo")]
    [InlineData("gen_random_uuid()", "NULL", "NULL", 0, "ck_decisoes_recorridas_versao")]
    public async Task DecisaoMalFormada_Recusada(string fase, string etapa, string alvo, int versao, string regra)
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        RecursoApresentado gravado = await cenario.GravarAsync();

        (await cenario.RecusaAsync(InserirDecisao(gravado, fase, etapa, alvo, versao))).ConstraintName.Should().Be(regra);
    }

    private static string InserirRecurso(CenarioDoRecursoGravado cenario, Guid processo, Guid inscricao, Guid prazo) => $"""
        INSERT INTO selecao.recursos_apresentados
            (id, processo_seletivo_id, inscricao_id, prazo_de_recurso_id, comprovante_inscricao_id, apresentado_em)
        VALUES (gen_random_uuid(), '{processo}', '{inscricao}', '{prazo}', '{cenario.Inscricao.ComprovanteId}', now());
        """;

    private static string InserirDecisao(RecursoApresentado recurso, string fase, string etapa, string alvo, int versao) => $"""
        INSERT INTO selecao.decisoes_recorridas
            (id, recurso_id, processo_seletivo_id, inscricao_id, tipo_fase_origem_id, etapa_processo_id, tipo_de_decisao, alvo, versao_em_que_entrou)
        VALUES (gen_random_uuid(), '{recurso.Id}', '{recurso.ProcessoSeletivoId}', '{recurso.InscricaoId}', {fase}, {etapa}, 'CLASSIFICACAO', {alvo}, {versao});
        """;
}
