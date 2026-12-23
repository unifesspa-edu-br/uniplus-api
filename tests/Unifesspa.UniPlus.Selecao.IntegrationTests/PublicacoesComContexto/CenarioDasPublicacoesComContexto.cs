namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using Npgsql;

internal sealed class CenarioDasPublicacoesComContexto
{
    internal Guid Processo { get; init; } = Guid.NewGuid();
    internal Guid Versao { get; init; } = Guid.NewGuid();
    internal Guid Documento { get; init; } = Guid.NewGuid();
    internal Guid Banca { get; } = Guid.NewGuid();
    internal Guid Chamada { get; } = Guid.NewGuid();
    internal string Item { get; } = $"fase:{Guid.NewGuid()}|RESULTADO|PRELIMINAR";

    internal Task PrepararAsync(NpgsqlConnection conexao) => ExecutarAsync(conexao, DadosIniciais());

    /// <summary>Grava o processo com a versão publicada, sem banca: o banco completo só aceita a banca com a declaração dela.</summary>
    internal Task PrepararSemBancaAsync(NpgsqlConnection conexao) => ExecutarAsync(conexao, DadosDoProcesso() + DadosDoDocumento() + DadosDaVersao());

    /// <summary>Grava o processo e um documento dele, sem versão publicada.</summary>
    internal Task PrepararOProcessoAsync(NpgsqlConnection conexao) => ExecutarAsync(conexao, DadosDoProcesso() + DadosDoDocumento());

    private string DadosIniciais() => DadosDoProcesso() + DadosDoDocumento() + DadosDaVersao() + DadosDaBanca();

    private string DadosDoProcesso() => $"""
            INSERT INTO selecao.processos_seletivos
                (id, nome, origem_candidatos, identificador_legivel, tipo_processo_origem_id, tipo_processo_codigo,
                 tipo_processo_nome, unidade_administradora_sigla, unidade_administradora_codigo,
                 unidade_administradora_identificador_no_endereco_web, unidade_administradora_nome,
                 unidade_administradora_tipo, situacao, unidade_administradora_origem_id, localidade_codigo_ibge,
                 localidade_nome, localidade_uf, created_at, is_deleted)
            VALUES ('{Processo}', 'Processo', 'INSCRICAO_PROPRIA', '{Processo}', '{Guid.NewGuid()}', 'PROCESSO',
                'Processo', 'UNI', 'UNI', 'uni', 'Unidade', 'OUTRO', 'PUBLICADO', '{Guid.NewGuid()}',
                '1504208', 'Marabá', 'PA', now(), false);
            """;

    private string DadosDoDocumento() => $"""
            INSERT INTO selecao.documentos_a_publicar
                (id, processo_seletivo_id, finalidade, nome_arquivo, formato, object_key, situacao, expira_em,
                 tamanho_bytes, hash_sha256, confirmado_em, object_key_confirmado, created_at)
            VALUES ('{Documento}', '{Processo}', 'DOCUMENTO_DO_EDITAL', 'edital.pdf', 'PDF', '{Documento}',
                'CONFIRMADO', now(), 1024, '{new string('a', 64)}', now(), '{Documento}', now());
            """;

    private string DadosDaVersao() => $"""
            INSERT INTO selecao.versoes_configuracao
                (id, processo_seletivo_id, numero_versao, vigente_a_partir_de, versao_do_formato, algoritmo_hash,
                 bytes_da_configuracao, conteudo_da_configuracao, hash_configuracao, ato_criador_id, ato_criador_hash, ator_usuario_conta_id)
            VALUES ('{Versao}', '{Processo}', 1, now(), '1.0', 'canonical-json/sha256@v1', '\x7b7d'::bytea,
                jsonb_build_object(), '{new string('a', 64)}', '{Guid.NewGuid()}', '{new string('a', 64)}', 'conta');
            """;

    private string DadosDaBanca() => $"""
            INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, filtro_de_modalidades_declarado)
            VALUES ('{Banca}', '{Processo}', 'banca', 'FASE', false);
            """;

    /// <summary>Uma banca do processo sem a declaração dela na fase, que o banco completo só aceita já retirada.</summary>
    internal string InserirBancaRetirada(Guid banca) => $"""
            INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, filtro_de_modalidades_declarado, retirada_na_versao)
            VALUES ('{banca}', '{Processo}', 'banca_de_recurso', 'FASE', false, 1);
            """;

    internal string InserirAto(Guid ato) => $"""
        INSERT INTO selecao.atos_do_processo
            (id, processo_seletivo_id, tipo_codigo, tipo_nome, assinante, data_do_ato, publicado_em,
             identificador_no_endereco_web_da_unidade_administradora, identificador_legivel_do_processo,
             documento_principal_id, created_at)
        VALUES ('{ato}', '{Processo}', 'RESULTADO', 'Resultado', 'Responsável', current_date, now(), 'uni', 'processo', '{Documento}', now());
        """;

    internal string InserirPublicacao(Guid ato, Guid? banca = null, int ciclo = 1, string? colunaNula = null) => $"""
        INSERT INTO selecao.publicacoes_com_contexto
            (ato_id, processo_seletivo_id, versao_configuracao_id, item_do_edital, chamada_id, ciclo, banca_id, antecessora_ato_id)
        VALUES ('{ato}', {Valor("processo_seletivo_id", $"'{Processo}'", colunaNula)},
            {Valor("versao_configuracao_id", $"'{Versao}'", colunaNula)}, {Valor("item_do_edital", $"'{Item}'", colunaNula)},
            {Valor("chamada_id", $"'{Chamada}'", colunaNula)}, {Valor("ciclo", ciclo.ToString(System.Globalization.CultureInfo.InvariantCulture), colunaNula)},
            {(banca is null ? "NULL" : $"'{banca}'")}, NULL);
        """;

    private static string Valor(string coluna, string valor, string? nula) => coluna == nula ? "NULL" : valor;

    internal static async Task ExecutarAsync(NpgsqlConnection conexao, string sql)
    {
        await using NpgsqlCommand comando = new(sql, conexao);
        await comando.ExecuteNonQueryAsync();
    }

    internal async Task<long> ContarAsync(NpgsqlConnection conexao, string tabela)
    {
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM selecao.{tabela} WHERE processo_seletivo_id = '{Processo}'", conexao);
        return (long)(await comando.ExecuteScalarAsync())!;
    }
}
