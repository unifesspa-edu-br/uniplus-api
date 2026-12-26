namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>
/// Um prazo de recurso gravado para um processo já publicado, com o ato e o arquivo que o banco exige. O preenchimento do recurso só pode
/// ser gravado com o prazo dele.
/// </summary>
internal static class PrazoDeRecursoNoBanco
{
    internal static async Task<Guid> AcrescentarAsync(UniPlusDbContext db, Guid processoId)
    {
        Guid ato = Guid.CreateVersion7();
        Guid prazo = Guid.CreateVersion7();
        await InserirAtoAsync(db, processoId, ato);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO selecao.prazos_de_recurso
                (id, processo_seletivo_id, ato_id, versao_configuracao_id, inicio_da_admissao, inicio_da_contagem, fim_exclusivo)
            SELECT {prazo}, processo_seletivo_id, {ato}, id, now(), now(), now() + interval '2 days'
            FROM selecao.versoes_configuracao WHERE processo_seletivo_id = {processoId} ORDER BY numero_versao LIMIT 1
            """);

        return prazo;
    }

    private static async Task InserirAtoAsync(UniPlusDbContext db, Guid processoId, Guid ato)
    {
        Guid documento = await InserirDocumentoDoEditalAsync(db, processoId);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO selecao.atos_do_processo
                (id, processo_seletivo_id, tipo_codigo, tipo_nome, assinante, data_do_ato, publicado_em,
                 identificador_no_endereco_web_da_unidade_administradora, identificador_legivel_do_processo,
                 documento_principal_id, created_at)
            VALUES ({ato}, {processoId}, 'RESULTADO', 'Resultado', 'Responsável', current_date, now(), 'uni', 'processo', {documento}, now())
            """);
    }

    private static async Task<Guid> InserirDocumentoDoEditalAsync(UniPlusDbContext db, Guid processoId)
    {
        Guid documento = Guid.CreateVersion7();
        string chave = documento.ToString();
        string hash = new('a', 64);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO selecao.documentos_a_publicar
                (id, processo_seletivo_id, finalidade, nome_arquivo, formato, object_key, situacao, expira_em,
                 tamanho_bytes, hash_sha256, confirmado_em, object_key_confirmado, created_at)
            VALUES ({documento}, {processoId}, 'DOCUMENTO_DO_EDITAL', 'resultado.pdf', 'PDF', {chave},
                'CONFIRMADO', now(), 1024, {hash}, now(), {chave}, now())
            """);

        return documento;
    }
}
