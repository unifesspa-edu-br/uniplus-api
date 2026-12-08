namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class AmpliaOsVinculosDaComposicaoFamiliarTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("AmpliaOsVinculosDaComposicaoFamiliar");
    private string _grupoDaSemente = null!;
    private string _modeloAntigo = null!;

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        foreach (ComandoDaSemente comando in SementePsrMedicina2027.ComandosDoTipoTermosEDados().Concat(SementePsrMedicina2027.ComandosDosModelos()))
            await _banco.ExecutarSqlAsync(comando.Texto);
        _grupoDaSemente = (await GrupoAsync()).Single();
        _modeloAntigo = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Migracoes", "Fixtures", "modelo-habilitacao-hml.json"));
        await GravarModeloAntigoAsync();
        await PrepararCatalogoAntigoAsync();
    }

    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migrar_ModeloPadrao_IgualaSementeEDevolveNoDown()
    {
        string[] catalogoAntigo = await CatalogoAtivoAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        CompararJson((await GrupoAsync()).Single(), _grupoDaSemente);
        CompararSemGrupo((await ModeloAsync()).Single(), _modeloAntigo);
        ConferirCatalogo(await CatalogoAsync());
        (await GuardaAsync()).Should().Equal("false");
        await _banco.AplicarNovamenteAsync(new AmpliaOsVinculosDaComposicaoFamiliar());
        await ConferirSementeAsync();
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        CompararJson((await ModeloAsync()).Single(), _modeloAntigo);
        (await CatalogoAtivoAsync()).Should().Equal(catalogoAntigo);
        (await GuardaAsync()).Should().Equal("true");
    }

    private async Task ConferirSementeAsync()
    {
        CompararJson((await GrupoAsync()).Single(), _grupoDaSemente);
        ConferirCatalogo(await CatalogoAsync());
    }

    private async Task GravarModeloAntigoAsync()
    {
        await using NpgsqlConnection conexao = new(_banco.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("UPDATE configuracao.modelos_formulario SET conteudo = @conteudo::jsonb WHERE codigo = 'PSR_MEDICINA_2027_HABILITACAO'", conexao);
        comando.Parameters.AddWithValue("conteudo", _modeloAntigo);
        (await comando.ExecuteNonQueryAsync()).Should().Be(1);
    }

    private Task<int> PrepararCatalogoAntigoAsync() => _banco.ExecutarSqlAsync("""
        UPDATE configuracao.opcoes_dos_dados o SET ordem = v.ordem, ativo = true
        FROM configuracao.dados_do_candidato d, (VALUES
            ('PROPRIO_CANDIDATO', 0), ('CONJUGE_OU_COMPANHEIRO', 1), ('FILHO_OU_ENTEADO', 2),
            ('PAI_OU_MAE', 3), ('PADRASTO_OU_MADRASTA', 4), ('IRMAO', 5), ('AVO', 6), ('NETO', 7), ('SOGRO', 8), ('GENRO_OU_NORA', 9), ('OUTRO_PARENTE', 10), ('NAO_PARENTE', 11)
        ) AS v(codigo, ordem)
        WHERE o.dado_do_candidato_id = d.id AND d.codigo = 'PARENTESCO_MEMBRO_FAMILIA' AND o.codigo = v.codigo;
        UPDATE configuracao.opcoes_dos_dados o SET ativo = false
        FROM configuracao.dados_do_candidato d WHERE o.dado_do_candidato_id = d.id AND d.codigo = 'PARENTESCO_MEMBRO_FAMILIA'
            AND o.codigo IN ('FILHO', 'ENTEADO', 'CUNHADO', 'BISNETO', 'TIO', 'SOBRINHO', 'PRIMO', 'MENOR_SOB_GUARDA', 'MENOR_SOB_TUTELA', 'PESSOA_SOB_CURATELA', 'RESPONSAVEL_LEGAL');
        UPDATE configuracao.opcoes_dos_dados o SET descricao = 'Sem parentesco', orientacao = 'Pessoa sem parentesco com o candidato que integra o grupo familiar.'
        FROM configuracao.dados_do_candidato d WHERE o.dado_do_candidato_id = d.id AND d.codigo = 'PARENTESCO_MEMBRO_FAMILIA' AND o.codigo = 'NAO_PARENTE';
        UPDATE configuracao.dados_do_candidato SET ativo = true WHERE codigo = 'SOB_GUARDA_MEMBRO_FAMILIA';
        """);

    private static void CompararJson(string atual, string esperado) =>
        JsonNode.DeepEquals(JsonNode.Parse(atual), JsonNode.Parse(esperado)).Should().BeTrue();

    private static void CompararSemGrupo(string atual, string esperado)
    {
        JsonNode modeloAtual = JsonNode.Parse(atual)!;
        JsonNode modeloEsperado = JsonNode.Parse(esperado)!;
        RemoverGrupo(modeloAtual);
        RemoverGrupo(modeloEsperado);
        JsonNode.DeepEquals(modeloAtual, modeloEsperado).Should().BeTrue();
    }

    private static void RemoverGrupo(JsonNode modelo)
    {
        JsonArray grupos = modelo["grupos"]!.AsArray();
        JsonNode grupo = grupos.Single(g => (string?)g!["codigo"] == "COMPOSICAO_FAMILIAR")!;
        grupos.Remove(grupo).Should().BeTrue();
    }

    private Task<string[]> ModeloAsync() => _banco.LerStringsAsync("SELECT conteudo::text FROM configuracao.modelos_formulario WHERE codigo = 'PSR_MEDICINA_2027_HABILITACAO'");

    [Fact]
    public async Task Migrar_TextosEditados_PreservaPerguntaDeRendaEIgnoraAjudaDaGuarda()
    {
        await _banco.ExecutarSqlAsync("""
            UPDATE configuracao.modelos_formulario SET conteudo = jsonb_set(jsonb_set(conteudo,
                '{grupos,0,subitens,1,rotulo}', '"Renda editada"'), '{grupos,0,subitens,2,ajuda}', '"Ajuda editada"')
            WHERE codigo = 'PSR_MEDICINA_2027_HABILITACAO'
            """);
        string[] catalogo = await CatalogoAtivoAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await GrupoAsync()).Single().Should().Contain("Renda editada").And.NotContain("Ajuda editada");
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        string grupo = (await GrupoAsync()).Single();
        grupo.Should().Contain("Renda editada").And.Contain("SOB_GUARDA_MEMBRO_FAMILIA").And.NotContain("DATA_NASCIMENTO_MEMBRO_FAMILIA");
        grupo.Should().NotContain("Ajuda editada").And.NotContain("OPCOES_PERMITIDAS");
        (await CatalogoAtivoAsync()).Should().Equal(catalogo);
        (await GuardaAsync()).Should().Equal("true");
    }

    [Theory]
    [InlineData("{grupos,0,subitens,1,restricoes}", "[{\"tipo\":\"EDITADA\"}]")]
    [InlineData("{grupos,0,subitens,2,exibicao}", "[[{\"codigoDoDado\":\"MAIOR_IDADE_MEMBRO_FAMILIA\",\"operador\":\"IGUAL\",\"valor\":true}]]")]
    public async Task Reverter_EstruturaEditadaDepoisDoUp_RecusaSemGravar(string caminho, string valor)
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await _banco.ExecutarSqlAsync($"""
            UPDATE configuracao.modelos_formulario SET conteudo = jsonb_set(conteudo,
                '{caminho}', '{valor}')
            WHERE codigo = 'PSR_MEDICINA_2027_HABILITACAO'
            """);
        string[] modelo = await ModeloAsync();
        string[] catalogo = await CatalogoAsync();
        Func<Task> reverter = () => _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await reverter.Should().ThrowAsync<PostgresException>()).Which.MessageText.Should().Contain("estrutura da composição familiar foi alterada");
        (await ModeloAsync()).Should().Equal(modelo);
        (await CatalogoAsync()).Should().Equal(catalogo);
        (await GuardaAsync()).Should().Equal("false");
    }

    [Fact]
    public async Task Migrar_GrupoRenomeadoEOrdemEditada_EncontraVinculoEPreservaOrdemRelativa()
    {
        await _banco.ExecutarSqlAsync("""
            UPDATE configuracao.modelos_formulario SET conteudo = jsonb_set(jsonb_set(jsonb_set(conteudo,
                '{grupos,0,codigo}', '"FAMILIA_EDITADA"'), '{grupos,0,subitens,0,ordem}', '9'),
                '{grupos,0,subitens,1,ordem}', '7') WHERE codigo = 'PSR_MEDICINA_2027_HABILITACAO'
            """);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await _banco.LerStringsAsync("""
            SELECT (g->'subitens')::text FROM configuracao.modelos_formulario m, jsonb_array_elements(m.conteudo->'grupos') g
            WHERE m.codigo = 'PSR_MEDICINA_2027_HABILITACAO' AND g->>'codigo' = 'FAMILIA_EDITADA'
            """)).Single().Should().Contain("DATA_NASCIMENTO_MEMBRO_FAMILIA").And.Contain("CATEGORIA_RENDA_MEMBRO_FAMILIA");
    }

    [Fact]
    public async Task Migrar_RascunhosEModeloIncompativel_RecusaTudoSemGravar()
    {
        await PrepararRecusasAsync();
        string[] antes = await GrupoAsync();
        string[] catalogo = await CatalogoAsync();
        Func<Task> migrar = () => _banco.Migrador.MigrateAsync(_banco.Atual);
        PostgresException erro = (await migrar.Should().ThrowAsync<PostgresException>()).Which;
        erro.MessageText.Should().Contain("RASCUNHO_OPCAO").And.Contain("RASCUNHO_DERIVADO").And.Contain("regra de opções");
        (await GrupoAsync()).Should().Equal(antes);
        (await CatalogoAsync()).Should().Equal(catalogo);
        (await GuardaAsync()).Should().Equal("true");
    }

    [Theory]
    [InlineData("SOB_GUARDA_MEMBRO_FAMILIA", "true")]
    [InlineData("PARENTESCO_MEMBRO_FAMILIA", "\"FILHO_OU_ENTEADO\"")]
    public async Task Migrar_RendaDependeDeDadoAntigo_RecusaSemGravar(string codigo, string valor)
    {
        await _banco.ExecutarSqlAsync($$"""
            UPDATE configuracao.modelos_formulario SET conteudo = jsonb_set(conteudo, '{grupos,0,subitens,1,exibicao}',
                '[[{"codigoDoDado":"{{codigo}}","operador":"IGUAL","valor":{{valor}}}]]')
            WHERE codigo = 'PSR_MEDICINA_2027_HABILITACAO'
            """);
        string[] modelo = await ModeloAsync();
        string[] catalogo = await CatalogoAsync();
        Func<Task> migrar = () => _banco.Migrador.MigrateAsync(_banco.Atual);
        (await migrar.Should().ThrowAsync<PostgresException>()).Which.MessageText.Should().Contain("depende da pergunta de guarda ou do vínculo antigo");
        (await ModeloAsync()).Should().Equal(modelo);
        (await CatalogoAsync()).Should().Equal(catalogo);
        (await GuardaAsync()).Should().Equal("true");
    }

    [Fact]
    public async Task Migrar_RespostasAntigas_PreservaLinhasInteiras()
    {
        await InserirRespostasAsync();
        string[] antes = await RespostasAsync();
        antes.Should().HaveCount(2);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await RespostasAsync()).Should().Equal(antes);
    }

    private Task<int> InserirRespostasAsync() => _banco.ExecutarSqlAsync("""
        INSERT INTO selecao.inscricoes (id, processo_seletivo_id, cpf_indice, conta_id, emissor_token, situacao, versao_formulario_id, revisao, created_at)
        VALUES ('10000000-0000-0000-0000-000000000001', gen_random_uuid(), decode(repeat('00', 32), 'hex'), 'conta-ficticia', 'emissor-ficticio', 'RASCUNHO', gen_random_uuid(), 1, '2026-01-01');
        INSERT INTO selecao.preenchimentos_do_formulario (id, inscricao_id, fase_chave, versao_configuracao_id, motivo, situacao, created_at)
        VALUES ('10000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001', 'HABILITACAO', gen_random_uuid(), 'IMPORTACAO', 'RASCUNHO', '2026-01-01');
        INSERT INTO selecao.respostas_da_inscricao (id, inscricao_id, preenchimento_id, codigo_do_dado, origem, tipo, valor_codigo, valor_sim_ou_nao)
        VALUES ('10000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000002', 'PARENTESCO_MEMBRO_FAMILIA', 'INFORMADA', 'OPCAO', 'FILHO_OU_ENTEADO', NULL),
               ('10000000-0000-0000-0000-000000000004', '10000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000002', 'SOB_GUARDA_MEMBRO_FAMILIA', 'INFORMADA', 'SIM_OU_NAO', NULL, true);
        """);

    private Task<string[]> RespostasAsync() => _banco.LerStringsAsync("""
        SELECT to_jsonb(r)::text FROM selecao.respostas_da_inscricao r WHERE inscricao_id = '10000000-0000-0000-0000-000000000001' ORDER BY id
        """);

    private Task<int> PrepararRecusasAsync() => _banco.ExecutarSqlAsync("""
        UPDATE configuracao.modelos_formulario SET conteudo = jsonb_set(conteudo, '{grupos,0,subitens,0,restricoes}', '[{"tipo":"EDITADA"}]')
        WHERE codigo = 'PSR_MEDICINA_2027_HABILITACAO';
        UPDATE configuracao.dados_do_candidato SET fonte_do_valor = 'RESUMO_DE_GRUPO:SOB_GUARDA_MEMBRO_FAMILIA'
        WHERE codigo = 'CATEGORIAS_RENDA_FAMILIA';
        INSERT INTO selecao.rascunhos_processos_seletivos (id, revisao, unidade_administradora_origem_id, documento, nome, created_at)
        VALUES (gen_random_uuid(), 1, gen_random_uuid(), '{"valor":"FILHO_OU_ENTEADO"}', 'RASCUNHO_OPCAO', '2026-01-01'),
               (gen_random_uuid(), 1, gen_random_uuid(), '{"dado":"CATEGORIAS_RENDA_FAMILIA"}', 'RASCUNHO_DERIVADO', '2026-01-01');
        """);

    private Task<string[]> GrupoAsync() => _banco.LerStringsAsync("""
        SELECT g::text FROM configuracao.modelos_formulario m, jsonb_array_elements(m.conteudo->'grupos') g
        WHERE m.codigo = 'PSR_MEDICINA_2027_HABILITACAO' AND g->>'codigo' = 'COMPOSICAO_FAMILIAR'
        """);
    private Task<string[]> GuardaAsync() => _banco.LerStringsAsync("SELECT ativo::text FROM configuracao.dados_do_candidato WHERE codigo = 'SOB_GUARDA_MEMBRO_FAMILIA'");
    private Task<string[]> CatalogoAsync() => _banco.LerStringsAsync(SqlCatalogo(false));
    private Task<string[]> CatalogoAtivoAsync() => _banco.LerStringsAsync(SqlCatalogo(true));
    private static string SqlCatalogo(bool ativos) => $"""
        SELECT jsonb_build_array(o.codigo, o.descricao, o.orientacao, o.ordem, o.ativo)::text
        FROM configuracao.opcoes_dos_dados o JOIN configuracao.dados_do_candidato d ON d.id = o.dado_do_candidato_id
        WHERE d.codigo = 'PARENTESCO_MEMBRO_FAMILIA' {(ativos ? "AND o.ativo" : "")} ORDER BY o.ordem
        """;
    private static void ConferirCatalogo(string[] gravado)
    {
        Guid id = DadoCandidatoSeed.Itens.Single(static d => d.Codigo == "PARENTESCO_MEMBRO_FAMILIA").Id;
        DadoValorDominioSeedItem[] esperados = DadoValorDominioSeed.Itens.Where(v => v.DadoCandidatoId == id).OrderBy(v => v.Ordem).ToArray();
        gravado.Should().HaveCount(esperados.Length);
        for (int i = 0; i < esperados.Length; i++)
        {
            DadoValorDominioSeedItem v = esperados[i];
            string json = System.Text.Json.JsonSerializer.Serialize(new object?[] { v.Codigo, v.Descricao, v.Orientacao, v.Ordem, v.Ativo });
            System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(gravado[i]), System.Text.Json.Nodes.JsonNode.Parse(json)).Should().BeTrue();
        }
    }
}
