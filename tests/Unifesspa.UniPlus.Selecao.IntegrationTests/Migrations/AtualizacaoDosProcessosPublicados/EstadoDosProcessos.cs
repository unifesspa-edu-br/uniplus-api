namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Security.Cryptography;
using System.Text.Json;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

internal sealed class EstadoDosProcessos(Dictionary<string, string[]> tabelas)
{
    private readonly Dictionary<string, string[]> _tabelas = tabelas;
    internal IReadOnlyDictionary<Guid, JsonElement> Inscricoes { get; private init; } = null!;
    private static readonly string[] Tabelas =
    [
        "processos_seletivos", "versoes_configuracao", "certames_divulgados", "inscricoes",
        "comprovantes_inscricao", "preenchimentos_do_formulario", "respostas_da_inscricao",
        "aceites_da_inscricao", "enderecos_da_inscricao", "configuracoes_de_vagas", "vagas_ofertadas", "bancas_requeridas", "bancas_da_etapa",
        "atos_do_processo"
    ];

    internal static async Task<EstadoDosProcessos> RegistrarAsync(BancoParadoNaMigrationAnterior banco)
    {
        (await banco.ContarAsync("SELECT count(*) FROM selecao.processos_seletivos WHERE situacao = 'PUBLICADO'"))
            .Should().Be(2);
        await ConferirResumosAsync(banco);
        Dictionary<string, string[]> tabelas = [];
        foreach (string tabela in Tabelas) tabelas.Add(tabela, await LerTabelaAsync(banco, tabela));
        return new EstadoDosProcessos(tabelas) { Inscricoes = await LerInscricoesAsync(banco) };
    }

    private const string ConsultaDasInscricoes = """
            SELECT jsonb_build_object('id', i.id, 'processo', i.processo_seletivo_id, 'preenchimento', to_jsonb(p),
                'respostas', (SELECT jsonb_agg(to_jsonb(r) ORDER BY r.codigo_do_dado, r.posicao)
                    FROM selecao.respostas_da_inscricao r WHERE r.preenchimento_id = p.id AND r.ocorrencia_id IS NULL),
                'enderecos', (SELECT jsonb_agg(to_jsonb(e)) FROM selecao.enderecos_da_inscricao e
                    WHERE e.preenchimento_id = p.id AND e.ocorrencia_id IS NULL),
                'aceites', (SELECT jsonb_agg(to_jsonb(a) ORDER BY a.ordem) FROM selecao.aceites_da_inscricao a WHERE a.preenchimento_id = p.id),
                'comprovante', to_jsonb(c))::text
            FROM selecao.inscricoes i JOIN selecao.preenchimentos_do_formulario p ON p.inscricao_id = i.id AND p.formulario_codigo = 'INSCRICAO'
            JOIN selecao.comprovantes_inscricao c ON c.inscricao_id = i.id
            """;

    private static async Task<Dictionary<Guid, JsonElement>> LerInscricoesAsync(BancoParadoNaMigrationAnterior banco)
    {
        string[] linhas = await banco.LerStringsAsync(ConsultaDasInscricoes);
        linhas.Should().HaveCount(2);
        return linhas.Select(static linha => JsonSerializer.Deserialize<JsonElement>(linha))
            .ToDictionary(static linha => linha.GetProperty("id").GetGuid());
    }

    internal async Task ConferirAsync(BancoParadoNaMigrationAnterior banco)
    {
        EstadoDosProcessos atual = await RegistrarAsync(banco);
        foreach (string tabela in Tabelas)
            atual._tabelas[tabela].Should().Equal(_tabelas[tabela], $"os dados de {tabela} devem permanecer iguais");
        (await banco.ContarAsync(ConsultaDosAtosComMarcaDeContextoErrada)).Should().Be(0, "a marca do ato original deve ser calculada para os atos existentes");
        (await banco.ContarAsync(ConsultaDasNovasColunasPreenchidas)).Should().Be(0, "as novas colunas devem permanecer nulas");
    }

    private const string ConsultaDasNovasColunasPreenchidas = """
        SELECT (SELECT count(*) FROM selecao.processos_seletivos WHERE tipo_ato_referencia_analise IS NOT NULL)
            + (SELECT count(*) FROM selecao.bancas_requeridas WHERE criterio_atribuicao_do_recurso IS NOT NULL
                OR presidencia_pode_redesignar_analise IS NOT NULL OR presidencia_pode_redesignar_recurso IS NOT NULL
                OR banca_que_julga_o_recurso IS NOT NULL)
            + (SELECT count(*) FROM selecao.bancas_da_etapa WHERE criterio_atribuicao_do_recurso IS NOT NULL
                OR presidencia_pode_redesignar_analise IS NOT NULL OR presidencia_pode_redesignar_recurso IS NOT NULL
                OR banca_que_julga_o_recurso IS NOT NULL)
        """;

    private const string ConsultaDosAtosComMarcaDeContextoErrada = """
        SELECT count(*) FROM selecao.atos_do_processo
        WHERE aceita_identidade_com_contexto IS DISTINCT FROM
            (ato_corrigido_id IS NULL AND item_do_edital IS NULL AND ciclo_do_item IS NULL AND publicacao_substituida_id IS NULL)
        """;

    private const string ColunasNovasDasBancas = """
        ARRAY['lugar', 'data_de_liberacao_da_declaracao', 'endereco_institucional_da_sessao',
            'forma_da_sessao', 'forma_de_atribuicao', 'limite_de_cadastros_por_avaliador', 'local_da_sessao',
            'maximo_de_integrantes', 'minimo_de_integrantes', 'tem_vice_presidente',
            'tipo_documento_do_termo_codigo', 'tipo_documento_do_termo_origem_id',
            'impede_quem_avaliou_de_julgar_o_recurso', 'criterio_atribuicao_do_recurso',
            'presidencia_pode_redesignar_analise', 'presidencia_pode_redesignar_recurso', 'banca_que_julga_o_recurso']
        """;

    private static Task<string[]> LerTabelaAsync(BancoParadoNaMigrationAnterior banco, string tabela)
    {
        string linha = tabela switch
        {
            "bancas_requeridas" or "bancas_da_etapa" => $"to_jsonb(linha) - {ColunasNovasDasBancas}",
            "processos_seletivos" => "to_jsonb(linha) - 'tipo_ato_referencia_analise'",
            "atos_do_processo" => "to_jsonb(linha) - 'aceita_identidade_com_contexto'",
            _ => "to_jsonb(linha)",
        };
        return banco.LerStringsAsync($"SELECT ({linha})::text FROM selecao.{tabela} linha ORDER BY 1");
    }

    private static async Task ConferirResumosAsync(BancoParadoNaMigrationAnterior banco)
    {
        await using NpgsqlConnection conexao = new(banco.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT bytes_da_configuracao, hash_configuracao FROM selecao.versoes_configuracao", conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        int total = 0;
        while (await leitor.ReadAsync())
        {
            string resumo = Convert.ToHexStringLower(SHA256.HashData(leitor.GetFieldValue<byte[]>(0)));
            resumo.Should().Be(leitor.GetString(1).Trim());
            total++;
        }
        total.Should().Be(2);
    }
}
