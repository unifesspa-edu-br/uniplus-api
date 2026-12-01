namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text;

using AwesomeAssertions;

using Npgsql;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ExclusoesDoPreenchimentoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDosIndicesDaInscricao _cenario = new(fixture);

    [Fact(DisplayName = "A pessoa da família com documento não pode ser apagada")]
    public async Task ApagarPessoa_ComDocumento_BancoRecusa()
    {
        await _cenario.GravarAsync();
        Func<Task> apagar = () => _cenario.ExecutarAsync("DELETE FROM selecao.grupos_da_inscricao WHERE inscricao_id = @id AND membro_id = 'pessoa-1'");
        PostgresException erro = (await apagar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
        erro.ConstraintName.Should().Be("fk_apresentacoes_de_documento_grupos_da_inscricao");
    }

    [Fact(DisplayName = "Descartar o rascunho apaga preenchimento, linhas, documentos e arquivos")]
    public async Task DescartarRascunho_ComLinhasEDocumentos_ApagaTudo()
    {
        await _cenario.GravarAsync();
        (await _cenario.ContarAsync("arquivos_da_apresentacao", "inscricao_id = @id")).Should().Be(1);
        await _cenario.DescartarRascunhoAsync();
        foreach (string tabela in new[] { "preenchimentos_do_formulario", "respostas_da_inscricao", "enderecos_da_inscricao", "grupos_da_inscricao", "aceites_da_inscricao", "apresentacoes_de_documento", "arquivos_da_apresentacao", "correcoes_pendentes_inscricao" })
        {
            (await _cenario.ContarAsync(tabela, "inscricao_id = @id")).Should().Be(0, tabela);
        }
        (await _cenario.ContarAsync("apresentacoes_correcao", "correcao_pendente_id = @correcao")).Should().Be(0);
    }

    [Fact(DisplayName = "Apagar a alteração apaga seus documentos e arquivos e conserva os enviados")]
    public async Task ApagarCorrecaoPendente_ComDocumentoEArquivo_ConservaDocumentoEnviado()
    {
        await _cenario.GravarAsync();
        await _cenario.DuplicarAsync("arquivos_da_apresentacao", "'apresentacao_id', NULL, 'apresentacao_correcao_id', @apresentacao_correcao");
        await _cenario.ExecutarAsync("UPDATE selecao.preenchimentos_do_formulario SET situacao = 'ENVIADO', enviado_em = TIMESTAMPTZ '2026-01-01 12:00:00+00' WHERE id = @preenchimento");
        await _cenario.ExecutarAsync("UPDATE selecao.arquivos_da_apresentacao SET apresentado_em = TIMESTAMPTZ '2026-01-01 12:00:00+00' WHERE id = @arquivo");
        (await _cenario.ContarAsync("arquivos_da_apresentacao", "apresentacao_correcao_id = @apresentacao_correcao")).Should().Be(1);
        (await _cenario.ExecutarAsync("DELETE FROM selecao.correcoes_pendentes_inscricao WHERE id = @correcao")).Should().Be(1);
        (await _cenario.ContarAsync("apresentacoes_correcao", "correcao_pendente_id = @correcao")).Should().Be(0);
        (await _cenario.ContarAsync("arquivos_da_apresentacao", "apresentacao_correcao_id = @apresentacao_correcao")).Should().Be(0);
        (await _cenario.ContarAsync("apresentacoes_de_documento", "inscricao_id = @id")).Should().Be(1);
        (await _cenario.ContarAsync("arquivos_da_apresentacao", "id = @arquivo AND apresentado_em IS NOT NULL")).Should().Be(1);
    }

    [Fact(DisplayName = "O conteúdo da correção pendente fica cifrado no banco")]
    public async Task ConteudoDaCorrecaoPendente_Gravado_ColunaNaoContemTextoClaro()
    {
        await _cenario.GravarAsync();
        await _cenario.GravarConteudoCifradoAsync();
        byte[] cifrado = await _cenario.LerConteudoCifradoAsync();
        Encoding.UTF8.GetString(cifrado).Should().NotContain(CenarioDosIndicesDaInscricao.TextoDaCorrecaoPendente);
    }
}
