namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal sealed record EstadoDasExigenciasNaRetificacao(string Exigencias, string Regras, string Versao)
{
    public static async Task<EstadoDasExigenciasNaRetificacao> LerAsync(IServiceProvider servicos, Guid processoId)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoExigido[] exigencias = await db.Set<DocumentoExigido>().AsNoTracking().Where(e => e.ProcessoSeletivoId == processoId).OrderBy(e => e.Id).ToArrayAsync();
        RegraDeComprovacao[] regras = await db.Set<RegraDeComprovacao>().AsNoTracking().Include(r => r.BasesLegais).Where(r => r.ProcessoSeletivoId == processoId).OrderBy(r => r.Id).ToArrayAsync();
        VersaoConfiguracao versao = await db.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == processoId).OrderByDescending(v => v.VigenteAPartirDe).ThenByDescending(v => v.NumeroVersao).FirstAsync();
        return new(SerializarExigencias(exigencias), SerializarRegras(regras), JsonSerializer.Serialize(new { versao.Id, versao.NumeroVersao, versao.HashConfiguracao, versao.ConfiguracaoCongeladaCanonica }));
    }

    private static string SerializarExigencias(DocumentoExigido[] exigencias) => JsonSerializer.Serialize(exigencias.Select(e => new
    {
        e.Id,
        Chave = e.Chave.Valor,
        e.Obrigatorio,
        e.TipoDocumentoOrigemId,
        e.TipoDocumentoCodigo,
        e.ExigidoNaFaseId,
    }));

    private static string SerializarRegras(RegraDeComprovacao[] regras) => JsonSerializer.Serialize(regras.Select(r => new
    {
        r.Id,
        r.RegraQueContemId,
        r.Ordem,
        r.Forma,
        r.DocumentoExigidoId,
        r.QuantidadeMinima,
        r.ConsequenciaDoDescumprimento,
        r.Distincao,
        r.GrupoDoFormularioParaRepeticao,
        BasesLegais = r.BasesLegais.OrderBy(b => b.Id),
    }));
}
