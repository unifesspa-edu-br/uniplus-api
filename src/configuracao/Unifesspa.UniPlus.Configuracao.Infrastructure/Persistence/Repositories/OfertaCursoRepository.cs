namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories.Ordenacao;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via DI em ConfiguracaoInfrastructureRegistration.")]
public sealed class OfertaCursoRepository : IOfertaCursoRepository
{
    /// <summary>
    /// Caractere de escape do <c>LIKE</c>, o mesmo que a normalização insere antes
    /// dos curingas. Precisa ser declarado: a sobrecarga de dois argumentos do
    /// <c>ILike</c> no Npgsql emite <c>ESCAPE ''</c>, que desliga o escape — as
    /// barras viram texto e <c>%</c> e <c>_</c> voltam a ser curingas.
    /// </summary>
    private const string EscapeDoLike = @"\";

    private readonly UniPlusDbContext _dbContext;

    public OfertaCursoRepository(UniPlusDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public Task<OfertaCurso?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return _dbContext.OfertasCurso
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
    }

    public async Task<OfertaCurso?> ObterComTurmasParaAlterarAsync(Guid id, CancellationToken cancellationToken)
    {
        // A trava vem antes da leitura rastreada, que então enxerga o que a transação anterior confirmou. A linha de uma oferta
        // excluída também é travada, mas o filtro de exclusão lógica a esconde da leitura: o resultado é nulo (404).
        await _dbContext.Database.ExecuteSqlRawAsync(
            $"SELECT 1 FROM {ConfiguracaoContribuicao.NomeDoEsquema}.ofertas_de_curso WHERE id = {{0}} FOR UPDATE",
            [id],
            cancellationToken).ConfigureAwait(false);

        return await _dbContext.OfertasCurso
            .Include(o => o.TurmasDeIngresso)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public void RemoverTurmaDeIngresso(TurmaDeIngresso turma)
    {
        ArgumentNullException.ThrowIfNull(turma);
        _dbContext.TurmasDeIngresso.Remove(turma);
    }

    public async Task<IReadOnlyList<TurmaDeIngresso>> ListarTurmasDeIngressoAsync(Guid ofertaId, CancellationToken cancellationToken) =>
        await TurmasDeOfertasVivas()
            .Where(t => t.OfertaCursoId == ofertaId)
            .OrderBy(t => t.AnoDeIngresso)
            .ThenBy(t => t.Numero)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<TurmaDeIngresso?> ObterTurmaDeIngressoAsync(Guid ofertaId, Guid turmaId, CancellationToken cancellationToken) =>
        TurmasDeOfertasVivas().FirstOrDefaultAsync(t => t.OfertaCursoId == ofertaId && t.Id == turmaId, cancellationToken);

    // A junção com as ofertas aplica o filtro de exclusão lógica: turma de oferta excluída não aparece em leitura alguma.
    private IQueryable<TurmaDeIngresso> TurmasDeOfertasVivas()
    {
        DbSet<OfertaCurso> ofertas = _dbContext.OfertasCurso;

        return _dbContext.TurmasDeIngresso.AsNoTracking().Where(t => ofertas.Any(o => o.Id == t.OfertaCursoId));
    }

    public Task<bool> CodigoExisteEntreVivosAsync(string codigo, Guid? excluirId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(codigo);

        return _dbContext.OfertasCurso
            .AsNoTracking()
            .Where(o => excluirId == null || o.Id != excluirId)
            .AnyAsync(o => o.Codigo == codigo, cancellationToken);
    }

    public Task<OfertaCurso?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken)
    {
        return _dbContext.OfertasCurso
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
    }

    public async Task<(IReadOnlyList<OfertaCurso> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)>
        ListarPaginadoAsync(
            IReadOnlyList<SortField> ordenacao,
            FiltroDasOfertasDeCurso filtro,
            string? afterSortKey,
            Guid? afterId,
            int limit,
            PaginationDirection direction,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ordenacao);
        ArgumentNullException.ThrowIfNull(filtro);

        string? termo = NormalizacaoTextual.PrepararTermoDeBusca(filtro.Busca);
        IQueryable<OfertaCursoOrdenada> query = OfertasFiltradas(filtro);

        OrderedKeysetPage<OfertaCursoOrdenada> page = await OrderedKeysetCursor
            .ApplyAsync(query, OrdenacaoDeCursos.DeOfertas(ordenacao, CondicoesDoFiltroDeOfertas(termo, filtro.CursoId)), afterSortKey, afterId, limit, direction, cancellationToken)
            .ConfigureAwait(false);

        return ([.. page.Items.Select(static linha => linha.Entidade)], page.Previous, page.Next);
    }

    /// <summary>
    /// O filtro opcional por curso é aplicado antes do keyset para que os EXISTS de prev/next o herdem; é
    /// apoiado por ix_ofertas_de_curso_curso_id. A busca alcança o curso ofertado pela coluna já normalizada, o código do
    /// curso, o código da oferta e a sigla da unidade — todos disponíveis sem junção adicional.
    /// </summary>
    private IQueryable<OfertaCursoOrdenada> OfertasFiltradas(FiltroDasOfertasDeCurso filtro)
    {
        IQueryable<OfertaCurso> ofertas = _dbContext.OfertasCurso.AsNoTracking();
        if (filtro.CursoId is { } curso)
        {
            ofertas = ofertas.Where(o => o.CursoId == curso);
        }

        IQueryable<OfertaCursoOrdenada> query = ComOrdenacaoDoCurso(ofertas);
        string? termo = NormalizacaoTextual.PrepararTermoDeBusca(filtro.Busca);
        return termo is null ? query : ComBusca(query, termo);
    }

    /// <summary>
    /// A oferta é ordenada pelo curso que oferta, e não navega até ele — as colunas do curso vêm desta junção. O filtro de
    /// soft-delete de cada lado é aplicado por convenção, então curso removido não ressuscita oferta.
    /// </summary>
    private IQueryable<OfertaCursoOrdenada> ComOrdenacaoDoCurso(IQueryable<OfertaCurso> ofertas) =>
        ofertas.Join(_dbContext.Cursos.AsNoTracking(), static oferta => oferta.CursoId, static curso => curso.Id, OfertaComOrdenacaoDoCurso);

    private static readonly Expression<Func<OfertaCurso, Curso, OfertaCursoOrdenada>> OfertaComOrdenacaoDoCurso = (oferta, curso) =>
        new OfertaCursoOrdenada
        {
            Id = oferta.Id,
            NomeOrdenacao = EF.Property<string>(curso, CursoConfiguration.NomeOrdenacaoPropriedade),
            Codigo = curso.Codigo,
            OfertaCodigo = oferta.Codigo,
            UnidadeSigla = oferta.UnidadeOfertante.Sigla,
            ProgramaDeOferta = oferta.ProgramaDeOferta,
            FormatoPedagogico = oferta.FormatoPedagogico,
            RegimeDeFuncionamento = oferta.RegimeDeFuncionamento,
            RegimeDeTurno = oferta.RegimeDeTurno,
            CriadoEm = oferta.CreatedAt,
            Entidade = oferta,
        };

    private static IQueryable<OfertaCursoOrdenada> ComBusca(IQueryable<OfertaCursoOrdenada> query, string termo)
    {
        string padrao = "%" + termo + "%";
        return query.Where(o =>
            EF.Functions.ILike(o.NomeOrdenacao, padrao, EscapeDoLike)
            || EF.Functions.ILike(FuncoesDaPlataforma.NormalizarParaComparacao(o.Codigo), padrao, EscapeDoLike)
            || EF.Functions.ILike(FuncoesDaPlataforma.NormalizarParaComparacao(o.OfertaCodigo), padrao, EscapeDoLike)
            || EF.Functions.ILike(FuncoesDaPlataforma.NormalizarParaComparacao(o.UnidadeSigla), padrao, EscapeDoLike));
    }

    public Task<int> ContarAsync(FiltroDasOfertasDeCurso filtro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        return OfertasFiltradas(filtro).CountAsync(cancellationToken);
    }

    /// <summary>
    /// O que reduziu a coleção antes da paginação — termo pesquisado e curso
    /// filtrado. Entra no resumo do cursor para que a continuação de um filtro
    /// não retome dentro de outro: sem isso, o cursor emitido para um curso
    /// retomaria na listagem de outro, a partir de uma posição que lá não existe.
    /// </summary>
    private static CondicoesDoFiltro CondicoesDoFiltroDeOfertas(string? termo, Guid? cursoId) =>
        CondicoesDoFiltro.De(ParteDoFiltro.De(termo), ParteDoFiltro.De(cursoId));

    public async Task AdicionarAsync(OfertaCurso ofertaCurso, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ofertaCurso);
        await _dbContext.OfertasCurso.AddAsync(ofertaCurso, cancellationToken).ConfigureAwait(false);
    }

    public void Remover(OfertaCurso ofertaCurso)
    {
        ArgumentNullException.ThrowIfNull(ofertaCurso);
        _dbContext.OfertasCurso.Remove(ofertaCurso);
    }
}
