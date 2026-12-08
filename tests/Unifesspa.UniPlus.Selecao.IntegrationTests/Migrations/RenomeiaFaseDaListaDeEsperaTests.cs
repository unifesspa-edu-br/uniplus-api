namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class RenomeiaFaseDaListaDeEsperaTests : IAsyncLifetime, IDisposable
{
    private const string Novo = "CONFIRMACAO_INTERESSE_LISTA_ESPERA";
    private const string Nome = "Confirmação de interesse da lista de espera";
    private const string Descricao = "Etapa em que a pessoa candidata da lista de espera confirma o interesse em continuar concorrendo";
    private readonly BancoParadoNaMigrationAnterior _banco = new("RenomeiaFaseDaListaDeEsperaParaConfirmacaoDeInteresse");

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        await _banco.ExecutarSqlAsync(Processos);
        await _banco.ExecutarSqlAsync(Referencias);
    }

    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Up_RenomeiaCadastro_PreservaQuantidadesDeLinhas()
    {
        string[] antes = await QuantidadesAsync();
        await SubirAsync();
        (await QuantidadesAsync()).Should().Equal(antes);
        await ConferirCadastroAsync();
    }

    [Fact]
    public async Task Up_RenomeiaProcessoEmRascunho_PreservaProcessoPublicado()
    {
        await SubirAsync();
        await ConferirProcessosAsync();
    }

    [Fact]
    public async Task Up_RenomeiaDocumentosDeRascunhoEFormulario_PreservaAtoEOutroRascunho()
    {
        await SubirAsync();
        await ConferirDocumentosAsync();
    }

    [Fact]
    public async Task Up_RenomeiaReferencias_IncluiPrecedenciaExcluida()
    {
        await SubirAsync();
        await ConferirReferenciasAsync();
    }

    [Fact]
    public async Task Up_RestricaoDoTipoDeFase_AceitaCodigoNovoERecusaAnterior()
    {
        await SubirAsync();
        await ConferirRestricaoAsync("configuracao.tipos_de_fase", "codigo", "f45e0000-0000-7000-8000-000000000014", "ck_tipos_de_fase_codigo_canonico");
    }

    [Fact]
    public async Task Up_RestricaoDaAntecessora_AceitaCodigoNovoERecusaAnterior()
    {
        await SubirAsync();
        await ConferirRestricaoAsync("configuracao.precedencias_entre_fases", "antecessora_codigo", "10000000-0000-4000-8000-000000000031", "ck_precedencias_entre_fases_antecessora_canonica");
    }

    [Fact]
    public async Task Up_RestricaoDaSucessora_AceitaCodigoNovoERecusaAnterior()
    {
        await SubirAsync();
        await ConferirRestricaoAsync("configuracao.precedencias_entre_fases", "sucessora_codigo", "10000000-0000-4000-8000-000000000032", "ck_precedencias_entre_fases_sucessora_canonica");
    }

    [Fact]
    public async Task Down_RestauraLinhasEJsons_IncrementaNovamenteApenasRevisaoAlterada()
    {
        string[] antes = await EstadoAsync();
        await SubirAsync();
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await EstadoAsync()).Should().Equal(antes);
        (await _banco.LerStringsAsync("SELECT revisao::text FROM selecao.rascunhos_processos_seletivos ORDER BY id"))
            .Should().Equal("9", "11");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Migracao_NomeEditado_PreservaNomeEAtualizaDescricaoPadrao(bool down)
    {
        await PrepararDirecaoAsync(down);
        await _banco.ExecutarSqlAsync("UPDATE configuracao.tipos_de_fase SET nome = 'Nome editado' WHERE codigo = '" + CodigoOrigem(down) + "'");
        await MigrarDirecaoAsync(down);
        (await _banco.LerStringsAsync("SELECT concat_ws('|', codigo, nome, descricao) FROM configuracao.tipos_de_fase WHERE id = 'f45e0000-0000-7000-8000-000000000014'"))
            .Should().Equal($"{CodigoDestino(down)}|Nome editado|{DescricaoDestino(down)}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Migracao_DescricaoEditada_PreservaDescricaoEAtualizaNomePadrao(bool down)
    {
        await PrepararDirecaoAsync(down);
        await _banco.ExecutarSqlAsync("UPDATE configuracao.tipos_de_fase SET descricao = 'Descrição editada' WHERE codigo = '" + CodigoOrigem(down) + "'");
        await MigrarDirecaoAsync(down);
        (await _banco.LerStringsAsync("SELECT concat_ws('|', codigo, nome, descricao) FROM configuracao.tipos_de_fase WHERE id = 'f45e0000-0000-7000-8000-000000000014'"))
            .Should().Equal($"{CodigoDestino(down)}|{NomeDestino(down)}|Descrição editada");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Migracao_NomeEditadoNaFaseDeRascunho_PreservaNomeEAlteraCodigo(bool down)
    {
        await PrepararDirecaoAsync(down);
        await _banco.ExecutarSqlAsync("UPDATE selecao.fases_cronograma SET tipo_fase_nome = 'Nome editado' WHERE id = '10000000-0000-4000-8000-000000000001'");
        await MigrarDirecaoAsync(down);
        (await _banco.LerStringsAsync("SELECT codigo || '|' || tipo_fase_nome FROM selecao.fases_cronograma WHERE id = '10000000-0000-4000-8000-000000000001'"))
            .Should().Equal($"{CodigoDestino(down)}|Nome editado");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Migracao_NomeEditadoOuAusenteNoDocumento_PreservaNomeEAlteraCodigos(bool down)
    {
        await PrepararDirecaoAsync(down);
        await PrepararNomesNoDocumentoAsync(down);
        await MigrarDirecaoAsync(down);
        string esperado = $"{{\"cronograma\":{{\"fases\":[{{\"tipoFaseCodigo\":\"{CodigoDestino(down)}\",\"tipoFaseNome\":\"Nome editado\"}},{{\"tipoFaseCodigo\":\"{CodigoDestino(down)}\"}}]}}}}";
        (await _banco.ContarAsync($"SELECT count(*) FROM selecao.rascunhos_processos_seletivos WHERE id = '10000000-0000-4000-8000-000000000021' AND revisao = {(down ? 9 : 8)} AND documento = '{esperado}'::jsonb"))
            .Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Migracao_CadastroExcluidoLogicamente_AlteraCodigo(bool down)
    {
        await PrepararDirecaoAsync(down);
        await InserirCadastroExcluidoAsync();
        await MigrarDirecaoAsync(down);
        (await _banco.ContarAsync($"SELECT count(*) FROM configuracao.tipos_de_fase WHERE id = '10000000-0000-4000-8000-000000000040' AND is_deleted AND codigo = '{CodigoDestino(down)}'"))
            .Should().Be(1);
    }

    private async Task PrepararDirecaoAsync(bool down)
    {
        if (down)
            await SubirAsync();
    }

    private Task MigrarDirecaoAsync(bool down) => _banco.Migrador.MigrateAsync(down ? _banco.Anterior : _banco.Atual);
    private static string CodigoOrigem(bool down) => down ? Novo : "LISTA_ESPERA";
    private static string CodigoDestino(bool down) => down ? "LISTA_ESPERA" : Novo;
    private static string NomeDestino(bool down) => down ? "Lista de espera" : Nome;
    private static string DescricaoDestino(bool down) => down ? "Fila de candidatos classificados além das vagas, convocados conforme as vagas são liberadas." : Descricao;

    private Task<int> PrepararNomesNoDocumentoAsync(bool down) => _banco.ExecutarSqlAsync($$$"""
        UPDATE selecao.rascunhos_processos_seletivos SET documento =
            '{"cronograma":{"fases":[{"tipoFaseCodigo":"{{{CodigoOrigem(down)}}}","tipoFaseNome":"Nome editado"},{"tipoFaseCodigo":"{{{CodigoOrigem(down)}}}"}]}}'::jsonb
        WHERE id = '10000000-0000-4000-8000-000000000021'
        """);

    private Task<int> InserirCadastroExcluidoAsync() => _banco.ExecutarSqlAsync("""
        INSERT INTO configuracao.tipos_de_fase
        SELECT (jsonb_populate_record(NULL::configuracao.tipos_de_fase, to_jsonb(t) ||
            '{"id":"10000000-0000-4000-8000-000000000040","is_deleted":true,"deleted_at":"2026-01-01T00:00:00Z"}'::jsonb)).*
        FROM configuracao.tipos_de_fase t WHERE id = 'f45e0000-0000-7000-8000-000000000014'
        """);

    private Task SubirAsync() => _banco.Migrador.MigrateAsync(_banco.Atual);

    private async Task ConferirCadastroAsync()
    {
        string[] dados = await _banco.LerStringsAsync("""
            SELECT concat_ws('|', codigo, nome, descricao) FROM configuracao.tipos_de_fase
            WHERE id = 'f45e0000-0000-7000-8000-000000000014'
            """);
        dados.Should().Equal($"{Novo}|{Nome}|{Descricao}");
    }

    private async Task ConferirProcessosAsync()
    {
        string[] fases = await _banco.LerStringsAsync("SELECT codigo || '|' || tipo_fase_nome FROM selecao.fases_cronograma ORDER BY id");
        fases.Should().Equal($"{Novo}|{Nome}", "LISTA_ESPERA|Lista de espera");
        (await _banco.LerStringsAsync("SELECT fase_codigo FROM selecao.etapas_processo ORDER BY id"))
            .Should().Equal(Novo, "LISTA_ESPERA");
    }

    private async Task ConferirDocumentosAsync()
    {
        (await _banco.ContarAsync($"""
            SELECT count(*) FROM selecao.rascunhos_processos_seletivos WHERE
            (id = '10000000-0000-4000-8000-000000000021' AND revisao = 8 AND documento = '{DocumentoNovo}'::jsonb)
            OR (id = '10000000-0000-4000-8000-000000000022' AND revisao = 11 AND documento = '{DocumentoSemFase}'::jsonb)
            """)).Should().Be(2);
        (await _banco.ContarAsync($"SELECT count(*) FROM configuracao.modelos_formulario WHERE id = '10000000-0000-4000-8000-000000000023' AND conteudo = '{FormularioNovo}'::jsonb"))
            .Should().Be(1);
    }

    private async Task ConferirReferenciasAsync()
    {
        (await _banco.ContarAsync($"""
            SELECT count(*) FROM configuracao.precedencias_entre_fases WHERE
            (id = '10000000-0000-4000-8000-000000000031' AND antecessora_codigo = '{Novo}' AND sucessora_codigo = 'CHAMADA' AND NOT is_deleted)
            OR (id = '10000000-0000-4000-8000-000000000032' AND sucessora_codigo = '{Novo}' AND antecessora_codigo = 'INSCRICAO' AND is_deleted)
            """)).Should().Be(2);
        (await _banco.ContarAsync($"SELECT count(*) FROM configuracao.dados_do_candidato WHERE codigo = 'CIN_TEM_DATA_DE_VALIDADE' AND fase_de_disponibilidade = '{Novo}'"))
            .Should().Be(1);
    }

    private async Task ConferirRestricaoAsync(string tabela, string coluna, string id, string restricao)
    {
        string sql = $"UPDATE {tabela} SET {coluna} = '{{0}}' WHERE id = '{id}'";
        (await _banco.ExecutarSqlAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, sql, Novo))).Should().Be(1);
        Func<Task> executar = () => _banco.ExecutarSqlAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, sql, "LISTA_ESPERA"));
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        erro.ConstraintName.Should().Be(restricao);
    }

    private Task<string[]> QuantidadesAsync() => _banco.LerStringsAsync(ConsultaQuantidades);
    private Task<string[]> EstadoAsync() => _banco.LerStringsAsync(ConsultaEstado);

    private const string DocumentoAntigo = """{"cronograma":{"fases":[{"tipoFaseCodigo":"LISTA_ESPERA","tipoFaseNome":"Lista de espera"},{"tipoFaseCodigo":"INSCRICAO","tipoFaseNome":"Inscrição"}]},"ato":{"tipoCodigo":"LISTA_ESPERA"}}""";
    private const string DocumentoNovo = """{"cronograma":{"fases":[{"tipoFaseCodigo":"CONFIRMACAO_INTERESSE_LISTA_ESPERA","tipoFaseNome":"Confirmação de interesse da lista de espera"},{"tipoFaseCodigo":"INSCRICAO","tipoFaseNome":"Inscrição"}]},"ato":{"tipoCodigo":"LISTA_ESPERA"}}""";
    private const string DocumentoSemFase = """{"cronograma":{"fases":[{"tipoFaseCodigo":"INSCRICAO","tipoFaseNome":"Inscrição"}]},"ato":{"tipoCodigo":"LISTA_ESPERA"}}""";
    private const string FormularioAntigo = """{"documentosExigidos":[{"faseCodigo":"LISTA_ESPERA","prazoDeEmissao":{"referencia":{"faseCodigo":"LISTA_ESPERA"}},"validade":{"referencia":{"faseCodigo":"LISTA_ESPERA"}}}],"gruposDeDocumentos":[{"documentos":[{"faseCodigo":"LISTA_ESPERA"}]}]}""";
    private const string FormularioNovo = """{"documentosExigidos":[{"faseCodigo":"CONFIRMACAO_INTERESSE_LISTA_ESPERA","prazoDeEmissao":{"referencia":{"faseCodigo":"CONFIRMACAO_INTERESSE_LISTA_ESPERA"}},"validade":{"referencia":{"faseCodigo":"CONFIRMACAO_INTERESSE_LISTA_ESPERA"}}}],"gruposDeDocumentos":[{"documentos":[{"faseCodigo":"CONFIRMACAO_INTERESSE_LISTA_ESPERA"}]}]}""";

    private const string Processos = """
        INSERT INTO selecao.processos_seletivos
            (id, nome, origem_candidatos, identificador_legivel, tipo_processo_origem_id, tipo_processo_codigo,
             tipo_processo_nome, unidade_administradora_sigla, unidade_administradora_codigo,
             unidade_administradora_identificador_no_endereco_web, unidade_administradora_nome,
             unidade_administradora_tipo, situacao, unidade_administradora_origem_id, localidade_codigo_ibge,
             localidade_nome, localidade_uf, created_at, is_deleted)
        VALUES ('10000000-0000-4000-8000-000000000001', 'Rascunho', 'INSCRICAO_PROPRIA', 'rascunho',
            '10000000-0000-4000-8000-000000000099', 'PROCESSO', 'Processo', 'UNI', 'UNI', 'uni',
            'Unidade', 'OUTRO', 'RASCUNHO', '10000000-0000-4000-8000-000000000099', '1504208',
            'Marabá', 'PA', '2026-01-01 00:00:00+00', false),
           ('10000000-0000-4000-8000-000000000002', 'Publicado', 'INSCRICAO_PROPRIA', 'publicado',
            '10000000-0000-4000-8000-000000000099', 'PROCESSO', 'Processo', 'UNI', 'UNI', 'uni',
            'Unidade', 'OUTRO', 'PUBLICADO', '10000000-0000-4000-8000-000000000099', '1504208',
            'Marabá', 'PA', '2026-01-01 00:00:00+00', false);
        INSERT INTO selecao.fases_cronograma
            (id, chave_local, processo_seletivo_id, ordem, tipo_fase_origem_id, codigo, tipo_fase_nome,
             origem_data, agrupa_etapas, permite_pedido_de_reenvio, coleta_inscricao, coleta_solicitacao_isencao,
             organizada_em_chamadas, created_at)
        SELECT id, 'fase', id, 1, 'f45e0000-0000-7000-8000-000000000014', 'LISTA_ESPERA', 'Lista de espera',
            'NA_EXECUCAO', false, false, false, false, false, '2026-01-01 00:00:00+00'
        FROM selecao.processos_seletivos WHERE id IN ('10000000-0000-4000-8000-000000000001', '10000000-0000-4000-8000-000000000002');
        INSERT INTO selecao.etapas_processo
            (id, chave_local, processo_seletivo_id, fase_codigo, nome, carater, tipo_etapa_origem_id,
             tipo_etapa_codigo, tipo_etapa_nome, tipo_etapa_admite_pontuacao, tipo_etapa_admite_eliminacao,
             tipo_etapa_nota_de_origem_no_enem, tipo_etapa_exige_correcao_independente, ordem, created_at)
        SELECT id, 'etapa', id, 'LISTA_ESPERA', 'Etapa', 'CLASSIFICATORIA',
            '10000000-0000-4000-8000-000000000099', 'ETAPA', 'Etapa', false, false, false, false, 1, '2026-01-01 00:00:00+00'
        FROM selecao.processos_seletivos WHERE id IN ('10000000-0000-4000-8000-000000000001', '10000000-0000-4000-8000-000000000002');
        """;

    private const string Referencias = $"""
        INSERT INTO selecao.rascunhos_processos_seletivos (id, revisao, unidade_administradora_origem_id, documento, created_at)
        VALUES ('10000000-0000-4000-8000-000000000021', 7, '10000000-0000-4000-8000-000000000099', '{DocumentoAntigo}', '2026-01-01 00:00:00+00'),
               ('10000000-0000-4000-8000-000000000022', 11, '10000000-0000-4000-8000-000000000099', '{DocumentoSemFase}', '2026-01-01 00:00:00+00');
        INSERT INTO configuracao.modelos_formulario (id, codigo, nome, serve_a_fase_de_inscricao, obrigatorio, conteudo, ativo, created_at)
        VALUES ('10000000-0000-4000-8000-000000000023', 'MODELO_TESTE', 'Modelo', false, false, '{FormularioAntigo}', true, '2026-01-01 00:00:00+00');
        INSERT INTO configuracao.precedencias_entre_fases (id, antecessora_codigo, sucessora_codigo, created_at, is_deleted, deleted_at)
        VALUES ('10000000-0000-4000-8000-000000000031', 'LISTA_ESPERA', 'CHAMADA', '2026-01-01 00:00:00+00', false, NULL),
               ('10000000-0000-4000-8000-000000000032', 'INSCRICAO', 'LISTA_ESPERA', '2026-01-01 00:00:00+00', true, '2026-01-01 00:00:00+00');
        UPDATE configuracao.dados_do_candidato SET fase_de_disponibilidade = 'LISTA_ESPERA' WHERE codigo = 'CIN_TEM_DATA_DE_VALIDADE';
        """;

    private const string ConsultaQuantidades = """
        SELECT concat_ws('|', (SELECT count(*) FROM configuracao.tipos_de_fase),
            (SELECT count(*) FROM configuracao.precedencias_entre_fases), (SELECT count(*) FROM configuracao.dados_do_candidato),
            (SELECT count(*) FROM configuracao.modelos_formulario), (SELECT count(*) FROM selecao.processos_seletivos),
            (SELECT count(*) FROM selecao.fases_cronograma), (SELECT count(*) FROM selecao.etapas_processo),
            (SELECT count(*) FROM selecao.rascunhos_processos_seletivos))
        """;

    private const string ConsultaEstado = """
        SELECT jsonb_build_array(
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM configuracao.tipos_de_fase t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM configuracao.precedencias_entre_fases t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM configuracao.dados_do_candidato t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM configuracao.modelos_formulario t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM selecao.processos_seletivos t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM selecao.fases_cronograma t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM selecao.etapas_processo t),
            (SELECT jsonb_agg(to_jsonb(t) - 'revisao' ORDER BY id) FROM selecao.rascunhos_processos_seletivos t))::text
        """;
}
