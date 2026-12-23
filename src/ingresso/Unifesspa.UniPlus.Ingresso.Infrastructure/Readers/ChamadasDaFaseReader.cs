namespace Unifesspa.UniPlus.Ingresso.Infrastructure.Readers;

using System.Linq.Expressions;

using Domain.Entities;
using Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

using Persistence;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;

public sealed class ChamadasDaFaseReader(UniPlusDbContext contexto) : IChamadasDaFaseReader
{
    private static readonly Expression<Func<Convocacao, ConvocadoDaChamada>> ComoConvocado = c => new ConvocadoDaChamada
    {
        Id = c.Id,
        InscricaoId = c.InscricaoId,
        OfertaCursoId = c.GrupoDeVagasDeOrigem.OfertaCursoOrigemId,
        CodigoDaOferta = c.GrupoDeVagasDeOrigem.Oferta.Codigo,
        NomeDoCurso = c.GrupoDeVagasDeOrigem.Oferta.CursoNome,
        ModalidadeCodigo = c.GrupoDeVagasDeOrigem.Modalidade.Codigo,
        ModalidadeNome = c.GrupoDeVagasDeOrigem.Modalidade.Nome,
        Posicao = c.Posicao,
        Situacao = c.Status,
        Tipo = c.Tipo,
    };

    public async Task<IReadOnlyList<ResumoDaChamada>> ListarAsync(
        Guid processoSeletivoId, ChaveLocal faseChave, CancellationToken cancellationToken = default) =>
        await Resumos(DaFase(processoSeletivoId, faseChave).OrderBy(c => c.Numero))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<ResumoDaChamada?> ObterAsync(
        Guid chamadaId, Guid processoSeletivoId, ChaveLocal faseChave, CancellationToken cancellationToken = default) =>
        Resumos(DaFase(processoSeletivoId, faseChave).Where(c => c.Id == chamadaId))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ProrrogacaoDaChamada>> ListarProrrogacoesAsync(
        Guid chamadaId, CancellationToken cancellationToken = default) =>
        await contexto.ProrrogacoesDaChamada
            .AsNoTracking()
            .Where(p => p.ChamadaId == chamadaId)
            .OrderBy(p => p.ProrrogadoEm)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<PaginaDeConvocados> ListarConvocadosAsync(
        Guid chamadaId,
        string? afterSortKey,
        Guid? afterId,
        int limit,
        PaginationDirection direction,
        CancellationToken cancellationToken = default)
    {
        OrderedKeysetPage<ConvocadoDaChamada> pagina = await OrderedKeysetCursor
            .ApplyAsync(
                Convocados(chamadaId), OrdemDosConvocados.Ordem, afterSortKey, afterId, limit, direction, cancellationToken)
            .ConfigureAwait(false);

        return new PaginaDeConvocados(pagina.Items, pagina.Previous, pagina.Next);
    }

    private IQueryable<Chamada> DaFase(Guid processoSeletivoId, ChaveLocal faseChave) =>
        contexto.Chamadas
            .AsNoTracking()
            .Where(c => c.ProcessoSeletivoId == processoSeletivoId && c.FaseChave == faseChave);

    // O total é contado no banco: a chamada pode ter milhares de convocações, e nenhuma é carregada.
    private IQueryable<ResumoDaChamada> Resumos(IQueryable<Chamada> chamadas)
    {
        // A árvore de expressão não aceita a propriedade de extensão que expõe a coleção.
        DbSet<Convocacao> convocacoes = contexto.Convocacoes;

        return chamadas.Select(c => new ResumoDaChamada(
            c.Id,
            c.Numero,
            c.DataPublicacao,
            c.PeriodoDeEnvio.Inicio,
            c.PeriodoDeEnvio.Fim,
            convocacoes.Count(convocacao => convocacao.ChamadaId == c.Id)));
    }

    private IQueryable<ConvocadoDaChamada> Convocados(Guid chamadaId) =>
        contexto.Convocacoes
            .AsNoTracking()
            .Where(c => c.ChamadaId == chamadaId)
            .Select(ComoConvocado);
}
