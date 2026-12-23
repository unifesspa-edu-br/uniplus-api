namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Migrations;

using AwesomeAssertions;

using Npgsql;

/// <summary>
/// A nova subida num banco em uso: não espera quem usa as tabelas quando as proteções estão certas e conserta a proteção
/// retirada, enfraquecida ou desabilitada. Vale nas versões 16 e 18 do PostgreSQL.
/// </summary>
public abstract class ProtecoesDoBancoNaSubidaTests(BancoPreparado servidor) : IAsyncLifetime
{
    private const string Aplicacao = "transacao-de-teste";

    private const string TravarTodasAsTabelas =
        """
        DO $$
        DECLARE
            v_tabela regclass;
        BEGIN
            FOR v_tabela IN SELECT c.oid FROM pg_class c
                WHERE c.relkind = 'r' AND c.relnamespace::regnamespace::text
                    IN ('plataforma', 'autorizacao', 'configuracao', 'organizacao', 'publicacoes', 'selecao', 'ingresso', 'discentes')
            LOOP
                EXECUTE format('LOCK TABLE %s IN ROW EXCLUSIVE MODE', v_tabela);
            END LOOP;
        END $$;
        """;

    private const string AlterarAsSementes =
        """
        UPDATE configuracao.tipos_processo SET nome = nome || ' x';
        UPDATE configuracao.tipos_etapa SET nome = nome || ' x';
        UPDATE configuracao.tipos_conceito SET nome = nome || ' x';
        UPDATE configuracao.tipos_de_banca SET nome = nome || ' x';
        """;

    // Definição e estado dos gatilhos, das restrições e dos índices dos esquemas da aplicação.
    private const string Catalogo =
        """
        SELECT 'gatilho ' || tgrelid::regclass || ' ' || tgname || ' ' || tgenabled::text || ' ' || pg_get_triggerdef(oid) AS item
        FROM pg_trigger WHERE NOT tgisinternal
        UNION ALL
        SELECT 'restrição ' || c.conrelid::regclass || ' ' || c.conname || ' ' || pg_get_constraintdef(c.oid) || ' '
            || (SELECT count(*) FROM pg_trigger t WHERE t.tgconstraint = c.oid AND t.tgenabled <> 'O')
        FROM pg_constraint c WHERE c.conrelid <> 0 AND c.connamespace::regnamespace::text NOT IN ('pg_catalog', 'information_schema')
        UNION ALL
        SELECT 'índice ' || indexrelid::regclass || ' ' || indisvalid || ' ' || pg_get_indexdef(indexrelid)
        FROM pg_index WHERE indrelid::regclass::text NOT LIKE 'pg\_%'
        ORDER BY item
        """;

    private string _cadeia = string.Empty;

    public async Task InitializeAsync() => _cadeia = await servidor.CopiarAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory(DisplayName = "A nova subida termina sem espera nem aviso enquanto outra transação usa as tabelas")]
    [InlineData(TravarTodasAsTabelas)]
    [InlineData(AlterarAsSementes)]
    public async Task NovaSubida_TabelasEmUso_TerminaSemEsperaNemAviso(string uso)
    {
        await using NpgsqlConnection emUso = await AbrirTransacaoAsync(uso);

        IReadOnlyList<string> avisos = await SubirAsync();

        avisos.Should().BeEmpty();
    }

    [Theory(DisplayName = "A subida conserta a proteção retirada, enfraquecida ou desabilitada")]
    [InlineData("DROP TRIGGER trg_atos_normativos_somente_insercao ON publicacoes.atos_normativos")]
    [InlineData("ALTER TABLE publicacoes.atos_normativos DISABLE TRIGGER trg_atos_normativos_somente_insercao")]
    [InlineData("ALTER TABLE publicacoes.atos_normativos ENABLE REPLICA TRIGGER trg_atos_normativos_somente_insercao")]
    [InlineData("""
        DROP TRIGGER trg_decisoes_da_homologacao_somente_insercao ON selecao.decisoes_da_homologacao;
        CREATE TRIGGER trg_decisoes_da_homologacao_somente_insercao AFTER DELETE ON selecao.decisoes_da_homologacao
            FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()
        """)]
    [InlineData("""
        CREATE FUNCTION selecao.sem_efeito() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN RETURN NEW; END';
        DROP TRIGGER verificar_banca_nao_retirada_para_designacao ON selecao.designacoes_na_banca;
        CREATE TRIGGER verificar_banca_nao_retirada_para_designacao BEFORE INSERT ON selecao.designacoes_na_banca
            FOR EACH ROW EXECUTE FUNCTION selecao.sem_efeito()
        """)]
    [InlineData("ALTER TABLE selecao.etapas_processo DROP CONSTRAINT uq_etapas_processo_processo_ordem")]
    [InlineData("""
        ALTER TABLE selecao.substituicoes_na_banca DROP CONSTRAINT ex_substituicoes_na_banca_periodo;
        ALTER TABLE selecao.substituicoes_na_banca ADD CONSTRAINT ex_substituicoes_na_banca_periodo
            EXCLUDE USING gist (designacao_substituida_id WITH =) WHERE (false)
        """)]
    [InlineData("""
        ALTER TABLE selecao.publicacoes_com_contexto DROP CONSTRAINT fk_publicacoes_com_contexto_processo;
        ALTER TABLE selecao.publicacoes_com_contexto ADD CONSTRAINT fk_publicacoes_com_contexto_processo
            FOREIGN KEY (processo_seletivo_id) REFERENCES selecao.processos_seletivos (id) ON DELETE RESTRICT NOT VALID
        """)]
    [InlineData("ALTER TABLE selecao.publicacoes_com_contexto DISABLE TRIGGER ALL")]
    [InlineData("ALTER TABLE selecao.bancas_requeridas DROP CONSTRAINT fk_bancas_requeridas_banca")]
    [InlineData("DROP TRIGGER trg_bancas_uma_declaracao ON selecao.bancas")]
    [InlineData("UPDATE pg_index SET indisvalid = false WHERE indexrelid = 'configuracao.ix_dias_nao_uteis_unicidade'::regclass")]
    [InlineData("""
        DROP INDEX configuracao.ix_termos_de_consentimento_nome_trgm;
        CREATE INDEX ix_termos_de_consentimento_nome_trgm ON configuracao.termos_de_consentimento (nome)
        """)]
    [InlineData("""
        CREATE TRIGGER trg_documentos_a_publicar_retencao_delete BEFORE DELETE ON selecao.documentos_a_publicar
            FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()
        """)]
    public async Task NovaSubida_ProtecaoAlterada_Conserta(string alteracao)
    {
        IReadOnlyList<string> antes = await LerAsync(Catalogo);
        await ExecutarAsync(alteracao);
        (await LerAsync(Catalogo)).Should().NotEqual(antes);

        await SubirAsync();

        (await LerAsync(Catalogo)).Should().Equal(antes);
    }

    [Fact(DisplayName = "Com a tabela em uso além do prazo, a subida falha, mantém o gatilho que havia e registra quem usa a tabela")]
    public async Task NovaSubida_TabelaEmUsoAlemDoPrazo_FalhaSemRetirarOGatilho()
    {
        await EnfraquecerOGatilhoAsync();
        IReadOnlyList<string> antes = await LerAsync(Catalogo);
        await using NpgsqlConnection emUso = await AbrirTransacaoAsync("SELECT count(*) FROM publicacoes.atos_normativos");
        using AvisosRegistrados avisos = new();

        Func<Task> subir = () => SubirAsync(avisos);

        (await subir.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*002_registro_somente_insercao*tentativas*");
        (await LerAsync(Catalogo)).Should().Equal(antes);
        avisos.Mensagens.Should().HaveCount(10);
        avisos.Mensagens.Should().Contain(m => m.Contains("tentativa 5 de 5") && m.Contains("trg_atos_normativos_somente_insercao"));
        avisos.Mensagens[^1].Should().Contain($"pid={emUso.ProcessID} aplicacao={Aplicacao} estado=idle in transaction")
            .And.NotContain("SELECT").And.NotContain("uniplus_test");
    }

    [Fact(DisplayName = "Quando a transação termina entre as tentativas, a subida continua e conserta o gatilho")]
    public async Task NovaSubida_TabelaLiberadaEntreTentativas_Conserta()
    {
        IReadOnlyList<string> certo = await LerAsync(Catalogo);
        await EnfraquecerOGatilhoAsync();
        NpgsqlConnection emUso = await AbrirTransacaoAsync("SELECT count(*) FROM publicacoes.atos_normativos");
        using AvisosRegistrados avisos = new();

        Task subida = SubirAsync(avisos);
        await EsperarOPrimeiroAvisoAsync(avisos, subida);
        await emUso.DisposeAsync();
        await subida;

        avisos.Mensagens.Should().Contain(m => m.Contains("tentativa 1 de 5"));
        (await LerAsync(Catalogo)).Should().Equal(certo);
    }

    [Fact(DisplayName = "A definição escrita de outra forma cria a restrição e gera aviso")]
    public async Task GarantirRestricao_DefinicaoDiferenteDaDoBanco_CriaEAvisa()
    {
        await ExecutarAsync("CREATE TABLE plataforma.principal (a integer)");

        IReadOnlyList<string> avisos = await ExecutarAsync(
            "SELECT plataforma.garantir_restricao('plataforma.principal', 'ck_principal', 'CHECK (a>0)')");

        avisos.Should().ContainSingle().Which.Should().Contain("ck_principal").And.Contain("CHECK ((a > 0))");
        (await LerAsync("SELECT conname::text FROM pg_constraint WHERE conname = 'ck_principal'")).Should().ContainSingle();
    }

    [Fact(DisplayName = "O índice diferente de que uma chave estrangeira depende fica no banco e gera aviso")]
    public async Task GarantirIndice_ChaveEstrangeiraDepende_MantemEAvisa()
    {
        await ExecutarAsync("""
            CREATE TABLE plataforma.principal (a integer, b integer);
            CREATE UNIQUE INDEX ux_principal ON plataforma.principal (a);
            CREATE TABLE plataforma.dependente (a integer REFERENCES plataforma.principal (a));
            """);

        IReadOnlyList<string> avisos = await ExecutarAsync("""
            SELECT plataforma.garantir_indice('plataforma.principal', 'ux_principal',
                'CREATE UNIQUE INDEX ux_principal ON plataforma.principal USING btree (a, b)')
            """);

        avisos.Should().ContainSingle().Which.Should().Contain("ux_principal");
        (await LerAsync("SELECT pg_get_indexdef('plataforma.ux_principal'::regclass)")).Should().ContainSingle().Which.Should().EndWith("(a)");
    }

    [Fact(DisplayName = "Com as extensões em outro esquema, a primeira e a segunda subida terminam sem aviso")]
    public async Task Subida_ExtensoesEmOutroEsquema_TerminaSemAviso()
    {
        _cadeia = await servidor.CriarVazioAsync();
        await ExecutarAsync("""
            CREATE SCHEMA extensoes;
            CREATE EXTENSION pg_trgm SCHEMA extensoes;
            CREATE EXTENSION btree_gist SCHEMA extensoes;
            DO $$ BEGIN EXECUTE format('ALTER DATABASE %I SET search_path = public, extensoes', current_database()); END $$;
            """);

        // No banco vazio, o EF registra a consulta ao histórico que ainda não existe; aqui importam os avisos dos scripts.
        (await SubirAsync()).Should().NotContain(aviso => aviso.Contains("script SQL", StringComparison.Ordinal));
        (await SubirAsync()).Should().BeEmpty();

        (await LerAsync("SELECT pg_get_indexdef('configuracao.ix_termos_de_consentimento_nome_trgm'::regclass)"))
            .Should().ContainSingle().Which.Should().Contain("gin_trgm_ops");
    }

    // A subida que termina, com ou sem falha, encerra a espera: quem chama confere o resultado dela.
    private static async Task EsperarOPrimeiroAvisoAsync(AvisosRegistrados avisos, Task subida)
    {
        while (avisos.Mensagens.Count == 0 && !subida.IsCompleted)
        {
            await Task.Delay(50);
        }
    }

    private Task<IReadOnlyList<string>> EnfraquecerOGatilhoAsync() => ExecutarAsync("""
        DROP TRIGGER trg_atos_normativos_somente_insercao ON publicacoes.atos_normativos;
        CREATE TRIGGER trg_atos_normativos_somente_insercao BEFORE DELETE ON publicacoes.atos_normativos
            FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
        """);

    private async Task<IReadOnlyList<string>> SubirAsync()
    {
        using AvisosRegistrados avisos = new();
        await SubirAsync(avisos);
        return avisos.Mensagens;
    }

    private Task SubirAsync(AvisosRegistrados avisos) => BancoPreparado.SubirAsync(_cadeia, avisos);

    private async Task<NpgsqlConnection> AbrirTransacaoAsync(string sql)
    {
        string cadeia = new NpgsqlConnectionStringBuilder(_cadeia) { ApplicationName = Aplicacao }.ConnectionString;
        NpgsqlConnection conexao = new(cadeia);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new($"BEGIN; {sql}", conexao);
        await comando.ExecuteNonQueryAsync();
        return conexao;
    }

    private async Task<IReadOnlyList<string>> ExecutarAsync(string sql)
    {
        List<string> avisos = [];
        await using NpgsqlConnection conexao = new(_cadeia);
        conexao.Notice += (_, recebido) => avisos.Add(recebido.Notice.MessageText);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        await comando.ExecuteNonQueryAsync();
        return avisos;
    }

    private async Task<IReadOnlyList<string>> LerAsync(string sql)
    {
        List<string> linhas = [];
        await using NpgsqlConnection conexao = new(_cadeia);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        while (await leitor.ReadAsync())
        {
            linhas.Add(leitor.GetString(0));
        }

        return linhas;
    }
}

public sealed class ProtecoesDoBancoNaSubidaNoPostgres16Tests(BancoPreparadoNoPostgres16 servidor)
    : ProtecoesDoBancoNaSubidaTests(servidor), IClassFixture<BancoPreparadoNoPostgres16>;

public sealed class ProtecoesDoBancoNaSubidaNoPostgres18Tests(BancoPreparadoNoPostgres18 servidor)
    : ProtecoesDoBancoNaSubidaTests(servidor), IClassFixture<BancoPreparadoNoPostgres18>;
