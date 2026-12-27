namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ResultadosDasAvaliacoes;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

internal sealed record DadosDoDefinitivo(CenarioDoJulgamentoEmCurso Cenario, Guid Ato, Guid Chamada, Guid Julgamento)
{
    private Guid Processo => Cenario.Apresentado.ProcessoSeletivoId;
    private Guid Inscricao => Cenario.Apresentado.InscricaoId;

    internal string Publicar(bool preliminar) => $"""
        INSERT INTO selecao.atos_do_processo
            (id, processo_seletivo_id, tipo_codigo, tipo_nome, assinante, data_do_ato, publicado_em,
             identificador_no_endereco_web_da_unidade_administradora, identificador_legivel_do_processo, documento_principal_id, created_at)
        SELECT '{Ato}', '{Processo}', 'RESULTADO', 'Resultado', 'Responsável', current_date, now(), 'uni', 'processo', id, now()
        FROM selecao.documentos_a_publicar WHERE processo_seletivo_id = '{Processo}' LIMIT 1;
        INSERT INTO selecao.publicacoes_com_contexto
            (ato_id, processo_seletivo_id, versao_configuracao_id, item_do_edital, chamada_id, ciclo, banca_id, antecessora_ato_id)
        SELECT '{Ato}', '{Processo}', id, 'fase:{Guid.CreateVersion7()}|RESULTADO|{(preliminar ? "PRELIMINAR" : "DEFINITIVO")}', '{Chamada}', 1, NULL, NULL
        FROM selecao.versoes_configuracao WHERE processo_seletivo_id = '{Processo}' LIMIT 1;
        """;

    internal string Inserir(string? incorreto = null) => $"""
        INSERT INTO selecao.julgamentos_do_definitivo (id, ato_id, processo_seletivo_id, chamada_id, inscricao_id, julgamento_id)
        VALUES ('{Guid.CreateVersion7()}', '{Valor("ato", Ato, incorreto)}', '{Valor("processo", Processo, incorreto)}',
            '{Chamada}', '{Valor("inscricao", Inscricao, incorreto)}', '{Valor("julgamento", Julgamento, incorreto)}')
        """;

    internal string PublicarSemChamada(bool definitivo) => $"""
        INSERT INTO selecao.atos_do_processo
            (id, processo_seletivo_id, tipo_codigo, tipo_nome, assinante, data_do_ato, publicado_em,
             identificador_no_endereco_web_da_unidade_administradora, identificador_legivel_do_processo,
             documento_principal_id, created_at, item_do_edital, ciclo_do_item)
        SELECT '{Ato}', '{Processo}', 'RESULTADO', 'Resultado', 'Responsável', current_date, now(), 'uni', 'processo', id, now(),
            'fase:{Guid.CreateVersion7()}|RESULTADO|{(definitivo ? "DEFINITIVO" : "PRELIMINAR")}', 1
        FROM selecao.documentos_a_publicar WHERE processo_seletivo_id = '{Processo}' LIMIT 1
        """;

    internal string InserirSemChamada(string? incorreto = null) => $"""
        INSERT INTO selecao.julgamentos_do_definitivo (id, ato_id, processo_seletivo_id, chamada_id, inscricao_id, julgamento_id)
        VALUES ('{Guid.CreateVersion7()}', '{Valor("ato", Ato, incorreto)}', '{Valor("processo", Processo, incorreto)}',
            NULL, '{Inscricao}', '{Julgamento}')
        """;

    private static Guid Valor(string campo, Guid valor, string? incorreto) => campo == incorreto ? Guid.CreateVersion7() : valor;
}
