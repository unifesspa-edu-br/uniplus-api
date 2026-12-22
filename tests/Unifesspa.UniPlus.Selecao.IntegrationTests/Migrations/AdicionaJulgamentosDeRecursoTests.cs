namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

/// <summary>As tabelas do julgamento entram num banco que já tem inscrição, recurso e decisão da homologação, sem mudar nada do que existe.</summary>
[Trait("Category", "Integration")]
public sealed class AdicionaJulgamentosDeRecursoTests : IAsyncLifetime, IDisposable
{
    private static readonly string[] TabelasExistentes =
    [
        "processos_seletivos", "versoes_configuracao", "bancas", "designacoes_na_banca", "motivos_de_decisao", "inscricoes", "comprovantes_inscricao",
        "atos_do_processo", "prazos_de_recurso", "recursos_apresentados", "decisoes_recorridas", "versoes_do_recurso", "decisoes_da_homologacao",
    ];

    private static readonly string[] CriadosNoCenario =
    [
        "inscricao", "comprovante", "ato", "prazo", "recurso", "decisaoRecorrida", "fase", "designacao", "motivo", "julgamento",
        "encaminhamento", "propostaDevolvida", "proposta", "votacao", "seguinte", "encaminhamentoDoSeguinte", "propostaDoSeguinte",
    ];

    private readonly BancoParadoNaMigrationAnterior _banco = new("AdicionaJulgamentosDeRecurso");
    private readonly CenarioDasPublicacoesComContexto _processo = new();
    private readonly Dictionary<string, Guid> _identificadores;

    public AdicionaJulgamentosDeRecursoTests()
    {
        _identificadores = CriadosNoCenario.ToDictionary(static nome => nome, static _ => Guid.CreateVersion7(), StringComparer.Ordinal);
        _identificadores["processo"] = _processo.Processo;
        _identificadores["versao"] = _processo.Versao;
        _identificadores["banca"] = _processo.Banca;
    }

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        await using (NpgsqlConnection conexao = new(_banco.ConnectionString))
        {
            await conexao.OpenAsync();
            await _processo.PrepararAsync(conexao);
        }

        await _banco.ExecutarSqlAsync(_processo.InserirAto(_identificadores["ato"]) + InserirBancaEInscricao() + InserirRecurso() + InserirDecisaoDaHomologacao());
    }

    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact(DisplayName = "Subir, descer e subir de novo mantém iguais as linhas que já existiam")]
    public async Task Migration_ComDados_PreservaAsLinhasExistentes()
    {
        string[] antes = await LerLinhasExistentesAsync();
        antes.Select(static linha => linha.Split('|')[0]).Distinct().Should().BeEquivalentTo(TabelasExistentes);

        foreach (string destino in new[] { _banco.Atual, _banco.Anterior, _banco.Atual })
        {
            await _banco.Migrador.MigrateAsync(destino);
            (await LerLinhasExistentesAsync()).Should().Equal(antes);
        }
    }

    [Fact(DisplayName = "A decisão recorrida que já existia recebe julgamento")]
    public async Task Migration_ComDecisaoRecorridaAnterior_AceitaOJulgamentoDela()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);

        await _banco.ExecutarSqlAsync(LinhasDoJulgamento.JulgamentoDecididoESeguinte(_identificadores));

        (await _banco.ContarAsync($"""
            SELECT count(*) FROM selecao.recursos_do_julgamento r JOIN selecao.decisoes_recorridas d ON d.id = r.decisao_recorrida_id
            WHERE d.id = '{_identificadores["decisaoRecorrida"]}'
            """)).Should().Be(1);
    }

    [Fact(DisplayName = "Preparar o banco duas vezes não falha, não muda linha e protege as oito tabelas")]
    public async Task PrepararOBanco_DuasVezes_ProtegeSemMudarLinha()
    {
        string[] antes = await LerLinhasExistentesAsync();

        await _banco.Contexto.PrepararOBancoAsync();
        await _banco.Contexto.PrepararOBancoAsync();

        (await LerLinhasExistentesAsync()).Should().Equal(antes);
        string tabelas = string.Join(", ", LinhasDoJulgamento.Tabelas.Select(static tabela => $"'selecao.{tabela}'::regclass"));
        (await _banco.ContarAsync($"SELECT count(*) FROM pg_trigger WHERE NOT tgisinternal AND tgrelid IN ({tabelas})")).Should().Be(16);
    }

    private Task<string[]> LerLinhasExistentesAsync() => _banco.LerStringsAsync(
        string.Join(" UNION ALL ", TabelasExistentes.Select(static tabela => $"SELECT '{tabela}|' || to_jsonb(t)::text AS linha FROM selecao.{tabela} t")) + " ORDER BY linha");

    // A banca do cenário não tem declaração na fase nem na etapa; retirada, os scripts que conferem as declarações a aceitam.
    private string InserirBancaEInscricao() => $"""
        UPDATE selecao.bancas SET retirada_na_versao = 1 WHERE id = '{_processo.Banca}';
        INSERT INTO selecao.designacoes_na_banca
            (id, banca_id, pessoa_emissor, pessoa_conta_id, titularidade, funcao_na_banca, vigente_de, created_at)
        VALUES ('{_identificadores["designacao"]}', '{_processo.Banca}', 'emissor', 'conta', 'TITULAR', 'PRESIDENCIA', now(), now());
        INSERT INTO selecao.inscricoes
            (id, processo_seletivo_id, cpf_indice, conta_id, emissor_token, situacao, versao_formulario_id, revisao, created_at)
        VALUES ('{_identificadores["inscricao"]}', '{_processo.Processo}', decode(repeat('1', 64), 'hex'), 'conta', 'emissor', 'RASCUNHO', gen_random_uuid(), 0, now());
        INSERT INTO selecao.comprovantes_inscricao
            (id, inscricao_id, numero_inscricao, instante, hash_integridade, respostas, derivados, grupos, aceites, documentos)
        VALUES ('{_identificadores["comprovante"]}', '{_identificadores["inscricao"]}', '2026000001', now(), repeat('a', 64), jsonb_build_object(), jsonb_build_object(),
            jsonb_build_object(), jsonb_build_array(), jsonb_build_array());
        """;

    private string InserirRecurso() => $"""
        INSERT INTO selecao.prazos_de_recurso
            (id, processo_seletivo_id, ato_id, versao_configuracao_id, inicio_da_admissao, inicio_da_contagem, fim_exclusivo)
        VALUES ('{_identificadores["prazo"]}', '{_processo.Processo}', '{_identificadores["ato"]}', '{_processo.Versao}', now(), now(), now() + interval '2 days');
        INSERT INTO selecao.recursos_apresentados
            (id, processo_seletivo_id, inscricao_id, prazo_de_recurso_id, comprovante_inscricao_id, apresentado_em)
        VALUES ('{_identificadores["recurso"]}', '{_processo.Processo}', '{_identificadores["inscricao"]}', '{_identificadores["prazo"]}',
            '{_identificadores["comprovante"]}', now());
        INSERT INTO selecao.decisoes_recorridas
            (id, recurso_id, processo_seletivo_id, inscricao_id, tipo_fase_origem_id, tipo_de_decisao, versao_em_que_entrou)
        VALUES ('{_identificadores["decisaoRecorrida"]}', '{_identificadores["recurso"]}', '{_processo.Processo}', '{_identificadores["inscricao"]}',
            '{_identificadores["fase"]}', 'CLASSIFICACAO', 1);
        INSERT INTO selecao.versoes_do_recurso (id, recurso_id, numero, apresentada_em, hash_integridade, conteudo_cifrado, conteudo_hmac)
        VALUES (gen_random_uuid(), '{_identificadores["recurso"]}', 1, now(), repeat('a', 64), decode('01', 'hex'), decode('02', 'hex'));
        """;

    private string InserirDecisaoDaHomologacao() => $"""
        INSERT INTO selecao.motivos_de_decisao (id, tipo, codigo, descricao, sentido, ativo, created_at)
        VALUES ('{_identificadores["motivo"]}', 'HOMOLOGACAO_DAS_INSCRICOES', 'MOTIVO_DE_TESTE', 'Motivo fictício', 'FAVORAVEL', true, now());
        INSERT INTO selecao.decisoes_da_homologacao
            (id, processo_seletivo_id, versao_configuracao_id, banca_id, inscricao_id, item_do_edital, ciclo_do_item, resultado, motivo_id,
             decidido_por_conta, decidido_em)
        VALUES (gen_random_uuid(), '{_processo.Processo}', '{_processo.Versao}', '{_processo.Banca}', '{_identificadores["inscricao"]}', 'item', 1,
            'DEFERIDA', '{_identificadores["motivo"]}', 'conta', now());
        """;
}
