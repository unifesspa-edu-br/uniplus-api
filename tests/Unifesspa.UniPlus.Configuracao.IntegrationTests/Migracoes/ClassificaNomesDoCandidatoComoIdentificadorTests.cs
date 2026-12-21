namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class ClassificaNomesDoCandidatoComoIdentificadorTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("ClassificaNomesDoCandidatoComoIdentificador");

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migrar_BaseLimpa_ClassificaNomesEPreservaDemaisDados()
    {
        string[] antes = await CatalogoSemClassificacaoDosNomesAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await ClassificacoesAsync()).Should().Equal("DESEJA_NOME_SOCIAL:PESSOAL", "NOME:IDENTIFICADOR", "NOME_SOCIAL:IDENTIFICADOR");
        (await CatalogoSemClassificacaoDosNomesAsync()).Should().Equal(antes);
    }

    [Theory]
    [InlineData("PESSOAL")]
    [InlineData("IDENTIFICADOR")]
    public async Task Migrar_NomeAprovado_PreservaNomeEClassificaNomeSocial(string classificacao)
    {
        await _banco.ExecutarSqlAsync($"UPDATE configuracao.dados_do_candidato SET classificacao_protecao = '{classificacao}', protecao_situacao = 'APROVADA' WHERE codigo = 'NOME'");
        await RegistrarAtoAsync("APROVACAO", classificacao);
        string[] antes = await NomeAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await NomeAsync()).Should().Equal(antes);
        (await ClassificacoesAsync()).Should().Contain("NOME_SOCIAL:IDENTIFICADOR");
    }

    [Fact]
    public async Task Migrar_AtoRegistradoEmItemAindaPendente_PreservaNome()
    {
        await RegistrarAtoAsync("SOLICITACAO", "PESSOAL");
        string[] antes = await NomeAsync();
        (await ClassificacoesAsync()).Should().Contain("NOME:PESSOAL");
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await NomeAsync()).Should().Equal(antes);
        (await ClassificacoesAsync()).Should().Contain("NOME_SOCIAL:IDENTIFICADOR");
    }

    [Fact]
    public async Task Migrar_ItemAprovadoSemAtoRegistrado_PreservaNome()
    {
        await _banco.ExecutarSqlAsync("UPDATE configuracao.dados_do_candidato SET protecao_situacao = 'APROVADA' WHERE codigo = 'NOME'");
        string[] antes = await NomeAsync();
        (await ClassificacoesAsync()).Should().Contain("NOME:PESSOAL");
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await NomeAsync()).Should().Equal(antes);
        (await ClassificacoesAsync()).Should().Contain("NOME_SOCIAL:IDENTIFICADOR");
    }

    [Fact]
    public async Task Migrar_ItemNaoSemeadoPeloSistema_PreservaNome()
    {
        await _banco.ExecutarSqlAsync("UPDATE configuracao.dados_do_candidato SET semeado_pelo_sistema = false WHERE codigo = 'NOME'");
        string[] antes = await NomeAsync();
        (await ClassificacoesAsync()).Should().Contain("NOME:PESSOAL");
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await NomeAsync()).Should().Equal(antes);
    }

    [Fact]
    public async Task Migrar_SolicitacaoRegistrada_PreservaNome()
    {
        await _banco.ExecutarSqlAsync("UPDATE configuracao.dados_do_candidato SET protecao_situacao = 'SOLICITADA' WHERE codigo = 'NOME'");
        await RegistrarAtoAsync("SOLICITACAO", "PESSOAL");
        string[] antes = await NomeAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await NomeAsync()).Should().Equal(antes);
    }

    [Fact]
    public async Task Migrar_AjusteAceito_PreservaNome()
    {
        await _banco.ExecutarSqlAsync("UPDATE configuracao.dados_do_candidato SET classificacao_protecao = 'SENSIVEL', protecao_situacao = 'APROVADA', protecao_recomendada = 'SENSIVEL', protecao_aceita_em = now(), protecao_aceita_por = 'Pessoa fictícia' WHERE codigo = 'NOME'");
        await RegistrarAtoAsync("AJUSTE_RECOMENDADO", "SENSIVEL");
        await RegistrarAtoAsync("ACEITE", "SENSIVEL");
        string[] antes = await NomeAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await NomeAsync()).Should().Equal(antes);
        (await ClassificacoesAsync()).Should().Contain("NOME_SOCIAL:IDENTIFICADOR");
    }

    [Fact]
    public async Task Migrar_DuasVezesEDesfazer_PreservaItemComAto()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        string[] antes = await CatalogoAsync();
        await _banco.AplicarNovamenteAsync(new ClassificaNomesDoCandidatoComoIdentificador());
        (await CatalogoAsync()).Should().Equal(antes);
        await RegistrarAtoAsync("APROVACAO", "IDENTIFICADOR");
        string[] nome = await NomeAsync();
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await NomeAsync()).Should().Equal(nome);
        (await ClassificacoesAsync()).Should().Contain("NOME_SOCIAL:PESSOAL");
    }

    [Fact]
    public async Task Migrar_RespostasGravadas_PreservaInscricaoPreenchimentoERespostas()
    {
        await InserirRespostasAsync();
        string[] antes = await LinhasDaInscricaoAsync();
        antes.Should().HaveCount(4);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LinhasDaInscricaoAsync()).Should().Equal(antes);
    }

    private Task<int> InserirRespostasAsync() => _banco.ExecutarSqlAsync("""
        INSERT INTO selecao.inscricoes (id, processo_seletivo_id, cpf_indice, conta_id, emissor_token, situacao, versao_formulario_id, revisao, created_at)
        VALUES ('10000000-0000-0000-0000-000000000001', gen_random_uuid(), decode(repeat('00', 32), 'hex'), 'conta-ficticia', 'emissor-ficticio', 'RASCUNHO', gen_random_uuid(), 1, '2026-01-01');
        INSERT INTO selecao.preenchimentos_do_formulario (id, inscricao_id, fase_chave, versao_configuracao_id, motivo, situacao, created_at)
        VALUES ('10000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001', 'HABILITACAO', gen_random_uuid(), 'IMPORTACAO', 'RASCUNHO', '2026-01-01');
        INSERT INTO selecao.respostas_da_inscricao (id, inscricao_id, preenchimento_id, codigo_do_dado, origem, tipo, valor_texto, valor_cifrado)
        VALUES ('10000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000002', 'NOME', 'INFORMADA', 'TEXTO', 'Pessoa fictícia', NULL),
               ('10000000-0000-0000-0000-000000000004', '10000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000002', 'NOME_SOCIAL', 'INFORMADA', 'TEXTO', NULL, decode('001122ff', 'hex'));
        """);

    private Task<string[]> LinhasDaInscricaoAsync() => _banco.LerStringsAsync("""
        SELECT linha FROM (
            SELECT '1' AS ordem, to_jsonb(i)::text AS linha FROM selecao.inscricoes i WHERE id = '10000000-0000-0000-0000-000000000001'
            UNION ALL SELECT '2', to_jsonb(p)::text FROM selecao.preenchimentos_do_formulario p WHERE inscricao_id = '10000000-0000-0000-0000-000000000001'
            UNION ALL SELECT id::text, to_jsonb(r)::text || COALESCE(encode(valor_cifrado, 'hex'), '') FROM selecao.respostas_da_inscricao r WHERE inscricao_id = '10000000-0000-0000-0000-000000000001'
        ) linhas ORDER BY ordem
        """);

    private Task<int> RegistrarAtoAsync(string ato, string classificacao) => _banco.ExecutarSqlAsync($"""
        INSERT INTO configuracao.atos_da_protecao_do_catalogo
            (id, cadastro, item_id, item_codigo, item_nome, ato, classificacao_protecao, hipotese_legal, finalidade_tratamento,
             ciclo, classificacao_recomendada, justificativa, diante_de_manifestacao_desfavoravel, ator_emissor, ator_conta_id, ator_nome, instante)
        SELECT gen_random_uuid(), 'DADO_DO_CANDIDATO', id, codigo, nome, '{ato}', '{classificacao}', hipotese_legal, finalidade_tratamento,
               1, CASE WHEN '{ato}' = 'AJUSTE_RECOMENDADO' THEN '{classificacao}' ELSE NULL END, NULL, false,
               'emissor-ficticio', 'conta-ficticia', 'Pessoa fictícia', now()
        FROM configuracao.dados_do_candidato WHERE codigo = 'NOME'
        """);

    private Task<string[]> NomeAsync() => _banco.LerStringsAsync("SELECT to_jsonb(d)::text FROM configuracao.dados_do_candidato d WHERE codigo = 'NOME'");
    private Task<string[]> CatalogoAsync() => _banco.LerStringsAsync("SELECT to_jsonb(d)::text FROM configuracao.dados_do_candidato d ORDER BY codigo");
    private Task<string[]> CatalogoSemClassificacaoDosNomesAsync() => _banco.LerStringsAsync("SELECT (CASE WHEN codigo IN ('NOME', 'NOME_SOCIAL') THEN to_jsonb(d) - 'classificacao_protecao' ELSE to_jsonb(d) END)::text FROM configuracao.dados_do_candidato d ORDER BY codigo");
    private Task<string[]> ClassificacoesAsync() => _banco.LerStringsAsync("SELECT codigo || ':' || classificacao_protecao FROM configuracao.dados_do_candidato WHERE codigo IN ('NOME', 'NOME_SOCIAL', 'DESEJA_NOME_SOCIAL') ORDER BY codigo");
}
