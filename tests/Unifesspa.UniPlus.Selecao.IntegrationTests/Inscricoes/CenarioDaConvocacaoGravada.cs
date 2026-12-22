namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>
/// Grava direto no banco o que só a convocação produz: um preenchimento com as suas linhas e um comprovante, com o
/// mesmo formulário que a pessoa já preencheu na inscrição.
/// </summary>
internal sealed class CenarioDaConvocacaoGravada(CenarioDaInscricaoGravada cenario)
{
    private const string InserirPreenchimento = """
        WITH novo AS (
            INSERT INTO selecao.preenchimentos_do_formulario
            SELECT copia.* FROM selecao.preenchimentos_do_formulario p,
                LATERAL jsonb_populate_record(p, jsonb_build_object('id', gen_random_uuid(), 'situacao', 'ENVIADO', 'enviado_em', now(),
                    'enviado_por', 'conta-1', 'convocacao_id', gen_random_uuid(), 'modalidade_codigo', 'LB_PPI', 'modalidade_nome', 'Cota de renda')) copia
            WHERE p.inscricao_id = @id
            LIMIT 1
            RETURNING id, inscricao_id)
        INSERT INTO selecao.respostas_da_inscricao (id, inscricao_id, preenchimento_id, codigo_do_dado, origem, tipo, valor_texto)
        SELECT gen_random_uuid(), inscricao_id, id, 'DADO_DA_CONVOCACAO', 'INFORMADA', 'TEXTO', 'resposta' FROM novo
        """;

    private const string InserirComprovante = """
        INSERT INTO selecao.comprovantes_inscricao
        SELECT copia.* FROM selecao.comprovantes_inscricao c,
            LATERAL jsonb_populate_record(c, jsonb_build_object('id', gen_random_uuid(), 'instante', now() + interval '1 day',
                'convocacao_id', gen_random_uuid(), 'formulario_codigo', 'HABILITACAO', 'versao_configuracao_id', gen_random_uuid(),
                'modalidade_codigo', 'LB_PPI', 'modalidade_nome', 'Cota de renda', 'oferta_curso_id', NULL)) copia
        WHERE c.inscricao_id = @id AND c.convocacao_id IS NULL
        LIMIT 1
        """;

    private const string ConsultarLinhas = """
        SELECT to_jsonb(p)::text FROM selecao.preenchimentos_do_formulario p WHERE p.inscricao_id = @id AND p.convocacao_id IS NOT NULL
        UNION ALL SELECT to_jsonb(r)::text FROM selecao.respostas_da_inscricao r JOIN selecao.preenchimentos_do_formulario p ON p.id = r.preenchimento_id
            WHERE p.inscricao_id = @id AND p.convocacao_id IS NOT NULL
        """;

    public async Task GravarPreenchimentoAsync(Guid inscricaoId) => await cenario.ExecutarAsync(InserirPreenchimento, inscricaoId);

    public async Task GravarComprovanteSemOfertaAsync(Guid inscricaoId) => await cenario.ExecutarAsync(InserirComprovante, inscricaoId);

    public async Task<Guid> PreenchimentoAsync(Guid inscricaoId) => (await cenario.ConsultarAsync(
        "SELECT id FROM selecao.preenchimentos_do_formulario WHERE inscricao_id = @id AND convocacao_id IS NOT NULL",
        inscricaoId, static r => r.GetGuid(0))).Single();

    public Task<List<string>> LinhasAsync(Guid inscricaoId) => cenario.ConsultarAsync(ConsultarLinhas, inscricaoId, static r => r.GetString(0));
}
