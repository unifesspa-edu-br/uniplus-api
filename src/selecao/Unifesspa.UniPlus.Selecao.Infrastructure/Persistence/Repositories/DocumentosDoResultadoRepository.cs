namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class DocumentosDoResultadoRepository(UniPlusDbContext context) : IDocumentosDoResultadoRepository
{
    public void Adicionar(DocumentoDoResultado documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        context.DocumentosDoResultado.Add(documento);
    }

    public Task<DocumentoDoResultado?> ObterAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.DocumentosDoResultado.AsNoTracking().Include(static documento => documento.Assinantes)
            .SingleOrDefaultAsync(documento => documento.Id == id, cancellationToken);

    // Consultas separadas: juntas, cada arquivo, com as inscrições dele, viria repetido por assinante.
    public Task<DocumentoDoResultado?> ObterDeCalculoDoItemAsync(
        Guid processoSeletivoId, string itemDoEdital, Guid id, CancellationToken cancellationToken = default) =>
        context.DocumentosDoResultado.AsNoTracking().AsSplitQuery()
            .Include(static documento => documento.Arquivos)
            .Include(static documento => documento.Assinantes)
            .Where(documento => documento.ProcessoSeletivoId == processoSeletivoId && documento.ItemDoEdital == itemDoEdital
                && documento.CalculoId != null)
            .SingleOrDefaultAsync(documento => documento.Id == id, cancellationToken);

    // Ordena também pelo identificador: dois pedidos podem ter o mesmo instante.
    public Task<DocumentoDoResultado?> ObterUltimoDeCalculoNoCicloAsync(OcorrenciaDoItemDoEdital item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        return context.DocumentosDoResultado.AsNoTracking().AsSplitQuery()
            .Include(static documento => documento.Assinantes)
            .Include(static documento => documento.Arquivos)
            .Where(documento => documento.ProcessoSeletivoId == item.ProcessoSeletivoId && documento.ItemDoEdital == item.ItemDoEdital
                && documento.CicloDoItem == item.CicloDoItem && documento.CalculoId != null)
            .OrderByDescending(static documento => documento.PedidoEm).ThenByDescending(static documento => documento.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<DocumentoDoResultado?> ObterUltimoDaChamadaAsync(
        Guid processoSeletivoId, Guid chamadaId, string itemDoEdital, CancellationToken cancellationToken = default) =>
        context.DocumentosDoResultado.AsNoTracking().AsSplitQuery()
            .Include(static documento => documento.Arquivos)
            .Include(static documento => documento.Assinantes)
            .Where(documento => documento.ProcessoSeletivoId == processoSeletivoId && documento.ChamadaId == chamadaId
                && documento.ItemDoEdital == itemDoEdital)
            .OrderByDescending(static documento => documento.PedidoEm).ThenByDescending(static documento => documento.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<DocumentoDoResultado?> ObterDaChamadaAsync(
        Guid processoSeletivoId, Guid chamadaId, string itemDoEdital, Guid id, CancellationToken cancellationToken = default) =>
        context.DocumentosDoResultado.AsNoTracking().AsSplitQuery()
            .Include(static documento => documento.Arquivos)
            .Include(static documento => documento.Assinantes)
            .SingleOrDefaultAsync(documento => documento.Id == id && documento.ProcessoSeletivoId == processoSeletivoId
                && documento.ChamadaId == chamadaId && documento.ItemDoEdital == itemDoEdital, cancellationToken);

    public Task<DocumentoDoResultado?> ObterParaAlteracaoAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.DocumentosDoResultado
            .FromSqlInterpolated($"SELECT * FROM selecao.documentos_do_resultado WHERE id = {id} FOR UPDATE")
            .Include(documento => documento.Assinantes)
            .AsTracking()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<DocumentoDoResultado?> ObterVigenteDaListaParaAlteracaoAsync(
        OrigemDoDocumento origem, OcorrenciaDoItemDoEdital item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(origem);
        ArgumentNullException.ThrowIfNull(item);
        return DaListaParaAlteracao(origem, item).AsTracking().SingleOrDefaultAsync(cancellationToken);
    }

    public Task<DocumentoDoResultado?> ObterVigenteDaListaComArquivosAsync(
        OrigemDoDocumento origem, OcorrenciaDoItemDoEdital item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(origem);
        ArgumentNullException.ThrowIfNull(item);
        return DaListaParaAlteracao(origem, item).AsTracking().AsSplitQuery()
            .Where(documento => documento.ProcessoSeletivoId == item.ProcessoSeletivoId)
            .Include(static documento => documento.Arquivos).Include(static documento => documento.Assinantes)
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<DocumentoDoResultado> DaListaParaAlteracao(OrigemDoDocumento origem, OcorrenciaDoItemDoEdital item)
    {
        string emGeracao = SituacaoDoDocumentoDoResultado.EmGeracao.Codigo();
        string pronto = SituacaoDoDocumentoDoResultado.Pronto.Codigo();

        return origem switch
        {
            CalculoDeOrigem => context.DocumentosDoResultado.FromSqlInterpolated(
                $"SELECT * FROM selecao.documentos_do_resultado WHERE processo_seletivo_id = {item.ProcessoSeletivoId} AND item_do_edital = {item.ItemDoEdital} AND ciclo_do_item = {item.CicloDoItem} AND calculo_id IS NOT NULL AND situacao IN ({emGeracao}, {pronto}) FOR UPDATE"),
            ChamadaDeOrigem chamada => context.DocumentosDoResultado.FromSqlInterpolated(
                $"SELECT * FROM selecao.documentos_do_resultado WHERE chamada_id = {chamada.ChamadaId} AND item_do_edital = {item.ItemDoEdital} AND ciclo_do_item = {item.CicloDoItem} AND situacao IN ({emGeracao}, {pronto}) FOR UPDATE"),
            _ => throw new ArgumentOutOfRangeException(nameof(origem), origem, "Origem desconhecida."),
        };
    }
}
