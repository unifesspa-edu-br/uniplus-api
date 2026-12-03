namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

public sealed class ClassificacaoDaConsultaDaInscricaoTests
{
    [Theory]
    [InlineData("SELECT i.id, i.conta_id FROM selecao.inscricoes AS i WHERE i.id = @id", "dono")]
    [InlineData("SELECT i.id, i.conta_id FROM selecao.inscricoes i WHERE i.id = @id LIMIT 1", "dono")]
    [InlineData("SELECT i.\"id\", i.conta_id FROM \"selecao\".\"inscricoes\" i WHERE i.id = @id LIMIT 1", "dono")]
    [InlineData("SELECT DISTINCT i.conta_id FROM selecao.inscricoes i WHERE i.processo_seletivo_id = @processo", "contas")]
    [InlineData("SELECT DISTINCT i.conta_id AS conta FROM selecao.inscricoes i WHERE i.id = @id", "contas")]
    [InlineData("SELECT i.id, coalesce(i.conta_id, i.conteudo) FROM selecao.inscricoes i WHERE i.id = @id", "conteudo")]
    [InlineData("SELECT i.id, (SELECT x.conta_id FROM selecao.inscricoes x) FROM selecao.inscricoes i WHERE i.id = @id", "conteudo")]
    [InlineData("SELECT * FROM selecao.inscricoes i WHERE i.id = @id", "conteudo")]
    [InlineData("SELECT i.id, i.conta_id, i.conteudo FROM selecao.inscricoes i WHERE i.id = @id", "conteudo")]
    [InlineData("SELECT i.id, i.conta_id FROM selecao.inscricoes i JOIN selecao.processos p ON p.id = i.id WHERE i.id = @id", "conteudo")]
    [InlineData("SELECT i.id, i.conta_id FROM selecao.outra_tabela i WHERE i.id = @id", "conteudo")]
    [InlineData("SELECT i.id, i.conta_id FROM selecao.inscricoes i WHERE i.id IN (SELECT x.id FROM selecao.inscricoes x)", "conteudo")]
    [InlineData("SELECT i.id, x.conta_id FROM selecao.inscricoes i WHERE i.id = @id", "conteudo")]
    public void TipoDaConsulta_SqlDaInscricao_ClassificaSomenteProjecoesPermitidas(string sql, string esperado)
    {
        ClassificacaoDaConsultaDaInscricao.TipoDaConsulta(sql).Should().Be(esperado);
    }
}
