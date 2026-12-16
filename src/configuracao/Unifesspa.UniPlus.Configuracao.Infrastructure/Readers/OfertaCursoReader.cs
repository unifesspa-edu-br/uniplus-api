namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Implementação de <see cref="IOfertaCursoReader"/> (ADR-0056): leitura direta
/// do banco de Configuração (<c>AsNoTracking</c>, query filter de soft-delete por
/// convenção). Sem cache — mesmo padrão do <c>ModalidadeReader</c>: o consumidor
/// congela por valor o que precisar (ADR-0061), dispensando releitura quente.
/// Ordena por <c>Id</c> ascendente.
/// </summary>
internal sealed class OfertaCursoReader : IOfertaCursoReader
{
    private readonly UniPlusDbContext _dbContext;

    public OfertaCursoReader(UniPlusDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<IdentificacaoAtualDaOferta>> ListarIdentificacoesAtuaisPorIdsAsync(
        IReadOnlyCollection<Guid> ofertaIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ofertaIds);
        if (ofertaIds.Count == 0)
        {
            return [];
        }

        List<OfertaCurso> ofertas = await ObterOfertasAsync(ofertaIds, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, string> cursos = await ObterCodigosDosCursosAsync(ofertas, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, Guid?> locais = await ObterCampiDosLocaisAsync(ofertas, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, CampusDaOferta> campi = await ObterCampiAsync(locais, cancellationToken).ConfigureAwait(false);
        return [.. ofertas.Where(oferta => cursos.ContainsKey(oferta.CursoId)).Select(oferta =>
            new IdentificacaoAtualDaOferta(oferta.Id, oferta.CursoId, cursos[oferta.CursoId],
                locais.GetValueOrDefault(oferta.LocalOfertaId) is { } campusId ? campi.GetValueOrDefault(campusId) : null))];
    }

    private Task<List<OfertaCurso>> ObterOfertasAsync(IReadOnlyCollection<Guid> ofertaIds, CancellationToken cancellationToken) =>
        _dbContext.OfertasCurso.AsNoTracking().Where(oferta => ofertaIds.Contains(oferta.Id)).ToListAsync(cancellationToken);

    private Task<Dictionary<Guid, string>> ObterCodigosDosCursosAsync(List<OfertaCurso> ofertas, CancellationToken cancellationToken)
    {
        List<Guid> cursoIds = [.. ofertas.Select(oferta => oferta.CursoId).Distinct()];
        return _dbContext.Cursos.AsNoTracking().Where(curso => cursoIds.Contains(curso.Id))
            .ToDictionaryAsync(curso => curso.Id, curso => curso.Codigo, cancellationToken);
    }

    private Task<Dictionary<Guid, Guid?>> ObterCampiDosLocaisAsync(List<OfertaCurso> ofertas, CancellationToken cancellationToken)
    {
        List<Guid> localIds = [.. ofertas.Select(oferta => oferta.LocalOfertaId).Distinct()];
        return _dbContext.LocaisOferta.IgnoreQueryFilters().AsNoTracking().Where(local => localIds.Contains(local.Id))
            .ToDictionaryAsync(local => local.Id, local => local.CampusResponsavelId, cancellationToken);
    }

    private Task<Dictionary<Guid, CampusDaOferta>> ObterCampiAsync(Dictionary<Guid, Guid?> locais, CancellationToken cancellationToken)
    {
        List<Guid> campusIds = [.. locais.Values.OfType<Guid>().Distinct()];
        return _dbContext.Campi.AsNoTracking().Where(campus => campusIds.Contains(campus.Id))
            .ToDictionaryAsync(campus => campus.Id, campus => new CampusDaOferta(campus.Id, campus.Sigla, campus.Nome), cancellationToken);
    }

    public async Task<IReadOnlyList<OfertaCursoView>> ListarVivasAsync(
        CancellationToken cancellationToken = default)
    {
        List<OfertaCurso> entidades = await _dbContext.OfertasCurso
            .AsNoTracking()
            .OrderBy(o => o.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return await ParaViewsAsync(entidades, cancellationToken).ConfigureAwait(false);
    }

    public async Task<OfertaCursoView?> ObterPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        OfertaCurso? entidade = await _dbContext.OfertasCurso
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
            .ConfigureAwait(false);

        return entidade is null ? null : await ParaViewComCadastrosAsync(entidade, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<OfertaCursoView>> ListarVivasPorCodigosAsync(
        IReadOnlyCollection<string> codigos,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(codigos);

        List<string> codigosDoLote = CodigosDoLote.Textuais(codigos);
        List<OfertaCurso> entidades = await _dbContext.OfertasCurso
            .AsNoTracking()
            .Where(o => codigosDoLote.Contains(o.Codigo))
            .OrderBy(o => o.Codigo)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return await ParaViewsAsync(entidades, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<OfertaCursoView>> ParaViewsAsync(List<OfertaCurso> entidades, CancellationToken cancellationToken)
    {
        Dictionary<Guid, CursoDaOferta> cursos = await ObterCursosAsync(
            [.. entidades.Select(o => o.CursoId).Distinct()], cancellationToken).ConfigureAwait(false);

        Dictionary<Guid, string> cidades = await ObterCidadesAsync(
            [.. entidades.Select(o => o.LocalOfertaId).Distinct()], cancellationToken).ConfigureAwait(false);

        return [.. entidades.Select(o => ParaView(o, cursos.GetValueOrDefault(o.CursoId), cidades[o.LocalOfertaId]))];
    }

    private async Task<OfertaCursoView> ParaViewComCadastrosAsync(OfertaCurso entidade, CancellationToken cancellationToken)
    {
        Dictionary<Guid, CursoDaOferta> cursos = await ObterCursosAsync(
            [entidade.CursoId], cancellationToken).ConfigureAwait(false);

        Dictionary<Guid, string> cidades = await ObterCidadesAsync(
            [entidade.LocalOfertaId], cancellationToken).ConfigureAwait(false);

        return ParaView(entidade, cursos.GetValueOrDefault(entidade.CursoId), cidades[entidade.LocalOfertaId]);
    }

    /// <summary>
    /// O nome, o grau e o grupo de área do ENEM de cada curso pedido. A oferta não navega até o
    /// curso, e o consumidor precisa deles para congelá-los junto da oferta; curso ausente da
    /// leitura deixa a oferta sem nome de curso e sem grupo, nunca fora da resposta.
    /// </summary>
    private Task<Dictionary<Guid, CursoDaOferta>> ObterCursosAsync(
        List<Guid> cursoIds,
        CancellationToken cancellationToken) =>
        _dbContext.Cursos
            .AsNoTracking()
            .Where(c => cursoIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Nome, c.Grau, c.GrupoAreaEnem })
            .ToDictionaryAsync(c => c.Id, c => new CursoDaOferta(c.Nome, c.Grau, c.GrupoAreaEnem), cancellationToken);

    private Task<Dictionary<Guid, string>> ObterCidadesAsync(List<Guid> localIds, CancellationToken cancellationToken) =>
        _dbContext.LocaisOferta
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => localIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.CidadeNome, cancellationToken);

    private static OfertaCursoView ParaView(OfertaCurso o, CursoDaOferta? curso, string cidade)
    {
        UnidadeOfertante unidade = o.UnidadeOfertante;
        GrupoCurso? grupoAreaEnem = curso?.GrupoAreaEnem;

        return new OfertaCursoView(
            o.Id, o.Codigo, o.CursoId, o.LocalOfertaId, unidade.OrigemId, unidade.Sigla, unidade.Nome, unidade.Tipo,
            o.ProgramaDeOferta.Codigo(), o.FormatoPedagogico.Codigo(),
            o.RegimeDeFuncionamento.Codigo(), o.RegimeDeTurno.Codigo(),
            [.. TurnosOferta.OrdenarCanonicamente(o.Turnos).Select(static turno => turno.Codigo())],
            o.CodigoEmec, o.CodigoNoSistemaAcademico, o.VagasAnuaisAutorizadas, o.BaseLegal, o.AtoAutorizacaoMec,
            grupoAreaEnem is null ? null : new GrupoAreaEnemView(grupoAreaEnem.Codigo, grupoAreaEnem.Rotulo),
            curso?.Nome ?? string.Empty, curso?.Grau ?? string.Empty, cidade);
    }

    private sealed record CursoDaOferta(string Nome, string Grau, GrupoCurso? GrupoAreaEnem);
}
