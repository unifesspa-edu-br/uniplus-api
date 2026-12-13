namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal static class RetratoDaAnaliseNoBanco
{
    internal static async Task<(string[] Versoes, string[] Motivos, string[] Atos, string[] Documentos, string Situacao, string[] Mensagens)> LerAsync(CascadingFixture fixture, Guid id)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<VersaoConfiguracao> versoes = await db.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == id).OrderBy(v => v.NumeroVersao).ToListAsync();
        string[] motivos = await db.Database.SqlQuery<string>($"SELECT to_jsonb(m)::text AS \"Value\" FROM selecao.motivos_de_decisao_do_processo m WHERE m.processo_seletivo_id = {id} ORDER BY m.id").ToArrayAsync();
        string[] atos = await db.Database.SqlQuery<string>($"SELECT to_jsonb(a)::text AS \"Value\" FROM selecao.atos_do_processo a WHERE a.processo_seletivo_id = {id} ORDER BY a.id").ToArrayAsync();
        string[] documentos = await db.Database.SqlQuery<string>($"SELECT to_jsonb(d)::text AS \"Value\" FROM selecao.documentos_a_publicar d WHERE d.processo_seletivo_id = {id} ORDER BY d.id").ToArrayAsync();
        string situacao = (await db.ProcessosSeletivos.AsNoTracking().SingleAsync(p => p.Id == id)).Situacao.ToString();
        string[] mensagens = await MensagensAsync(db, id);
        return ([.. versoes.Select(v => $"{v.NumeroVersao}:\"{v.HashConfiguracao}\"")], motivos, atos, documentos, situacao, mensagens);
    }

    private static Task<string[]> MensagensAsync(UniPlusDbContext db, Guid id) => db.Database.SqlQuery<string>($"""
        SELECT message_type || ':' || encode(body, 'base64') AS "Value" FROM wolverine.wolverine_outgoing_envelopes
        WHERE position(convert_to({id.ToString("D")}, 'UTF8') in body) > 0 ORDER BY 1
        """).ToArrayAsync();
}
