namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

/// <summary>Protege o conteúdo dos comprovantes; as consultas de metadados não carregam nem decifram as respostas.</summary>
public sealed class ComprovanteDaInscricaoRepository : IComprovanteDaInscricaoRepository
{
    private readonly UniPlusDbContext _dbContext;
    private readonly SensiveisDoComprovante _sensiveis;

    public ComprovanteDaInscricaoRepository(UniPlusDbContext dbContext, IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(encryption);
        ArgumentNullException.ThrowIfNull(blindIndex);
        _dbContext = dbContext;
        _sensiveis = new SensiveisDoComprovante(encryption, blindIndex);
    }

    public async Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ObterPrimeirosEnviosAsync(
        IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricoes);

        return await _dbContext.ComprovantesInscricao
            .AsNoTracking()
            .DaInscricao()
            .Where(c => inscricoes.Contains(c.InscricaoId))
            .GroupBy(static c => c.InscricaoId)
            .Select(static g => new { InscricaoId = g.Key, Primeiro = g.Min(static c => c.Instante) })
            .ToDictionaryAsync(static g => g.InscricaoId, static g => g.Primeiro, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<Guid, CodigosDeModalidadeDaInscricao>> ObterModalidadesDoComprovanteMaisRecenteAsync(
        IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricoes);
        var comprovantes = await UltimoDeCadaInscricao(inscricoes)
            .Select(c => new { c.InscricaoId, c.Modalidades, c.ModalidadesSegundaOpcao })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return comprovantes.Where(c => c.Modalidades is not null || c.ModalidadesSegundaOpcao is not null)
            .ToDictionary(c => c.InscricaoId, c => new CodigosDeModalidadeDaInscricao(
                [.. (c.Modalidades ?? []).Select(m => m.Codigo)], [.. (c.ModalidadesSegundaOpcao ?? []).Select(m => m.Codigo)]));
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ObterModalidadesDoCursoNoInstanteAsync(
        IReadOnlyCollection<Guid> inscricoes, Guid ofertaCursoId, DateTimeOffset instante, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricoes);
        var comprovantes = await UltimoDeCadaInscricao(inscricoes, instante)
            .Select(c => new { c.InscricaoId, c.OfertaCursoId, c.Modalidades, c.OfertaCursoSegundaOpcaoId, c.ModalidadesSegundaOpcao })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return comprovantes
            .Select(c => (c.InscricaoId, Codigos: CodigosDoCurso(
                ofertaCursoId, (c.OfertaCursoId, c.Modalidades), (c.OfertaCursoSegundaOpcaoId, c.ModalidadesSegundaOpcao))))
            .Where(static c => c.Codigos is not null)
            .ToDictionary(static c => c.InscricaoId, static c => c.Codigos!);
    }

    public async Task<IReadOnlyDictionary<Guid, bool>> ObterRespostasSimNoInstanteAsync(
        IReadOnlyCollection<Guid> inscricoes, string dadoCodigo, DateTimeOffset instante, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricoes);
        ArgumentException.ThrowIfNullOrWhiteSpace(dadoCodigo);
        var vigentes = await UltimoDeCadaInscricao(inscricoes, instante)
            .Select(c => new { c.Id, c.InscricaoId })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        HashSet<Guid> disseramSim = [.. await ComRespostaSim([.. vigentes.Select(static c => c.Id)], dadoCodigo)
            .ToListAsync(cancellationToken).ConfigureAwait(false)];

        return vigentes.ToDictionary(static c => c.InscricaoId, c => disseramSim.Contains(c.InscricaoId));
    }

    public Task<ComprovanteNaPosicao?> ObterComprovanteAsync(
        Guid inscricaoId, int numero, CancellationToken cancellationToken = default) =>
        LerNaPosicaoAsync(
            _dbContext.ComprovantesInscricao.AsNoTracking().DaInscricao().Where(c => c.InscricaoId == inscricaoId),
            numero, cancellationToken);

    public Task<ComprovanteNaPosicao?> ObterComprovanteDaConvocacaoAsync(
        Guid inscricaoId, Guid convocacaoId, string formularioCodigo, int numero, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(formularioCodigo);

        return LerNaPosicaoAsync(
            _dbContext.ComprovantesInscricao.AsNoTracking()
                .Where(c => c.InscricaoId == inscricaoId && c.ConvocacaoId == convocacaoId && c.FormularioCodigo == formularioCodigo),
            numero, cancellationToken);
    }

    public async Task<IReadOnlyList<ComprovantesDoFormularioNaConvocacao>> ContarComprovantesDasConvocacoesAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default) =>
        await _dbContext.ComprovantesInscricao.AsNoTracking()
            .Where(c => c.InscricaoId == inscricaoId && c.ConvocacaoId != null)
            .GroupBy(static c => new { c.ConvocacaoId, c.FormularioCodigo })
            .Select(static g => new ComprovantesDoFormularioNaConvocacao(g.Key.ConvocacaoId!.Value, g.Key.FormularioCodigo!, g.Count()))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    private async Task<ComprovanteNaPosicao?> LerNaPosicaoAsync(
        IQueryable<ComprovanteInscricao> emitidos, int numero, CancellationToken cancellationToken)
    {
        int total = await emitidos.CountAsync(cancellationToken).ConfigureAwait(false);
        if (numero < 1 || numero > total)
        {
            return null;
        }

        ComprovanteInscricao comprovante = await EmOrdemDeEmissao(emitidos).Skip(numero - 1).Take(1)
            .SingleAsync(cancellationToken).ConfigureAwait(false);
        await _sensiveis.RestaurarAsync(comprovante, cancellationToken).ConfigureAwait(false);

        return new ComprovanteNaPosicao(comprovante, numero, total);
    }

    public async Task<IReadOnlyList<EmissaoDoComprovante>> ObterEmissoesAsync(
        IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricoes);

        return await EmOrdemDeEmissao(_dbContext.ComprovantesInscricao.AsNoTracking().DaInscricao().Where(c => inscricoes.Contains(c.InscricaoId)))
            .Select(static c => new EmissaoDoComprovante(c.InscricaoId, c.Instante))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task AdicionarComprovanteAsync(ComprovanteInscricao comprovante, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comprovante);

        await _sensiveis.GuardarAsync(comprovante, cancellationToken).ConfigureAwait(false);
        _dbContext.ComprovantesInscricao.Add(comprovante);
    }

    // Sem instante limite, vale o último de todos. Quem chama projeta as colunas, para não trazer as respostas.
    private IQueryable<ComprovanteInscricao> UltimoDeCadaInscricao(
        IReadOnlyCollection<Guid> inscricoes, DateTimeOffset? instanteLimite = null)
    {
        IQueryable<ComprovanteInscricao> comprovantes = _dbContext.ComprovantesInscricao.AsNoTracking().DaInscricao()
            .Where(c => inscricoes.Contains(c.InscricaoId));
        if (instanteLimite is { } limite)
        {
            comprovantes = comprovantes.Where(c => c.Instante <= limite);
        }

        return comprovantes.Select(c => c.InscricaoId).Distinct().SelectMany(inscricao => comprovantes
            .Where(c => c.InscricaoId == inscricao)
            .OrderByDescending(c => c.Instante).ThenByDescending(c => c.Id)
            .Take(1));
    }

    // O banco compara e devolve só a inscrição: as colunas guardam todas as respostas, inclusive as que quem consulta
    // não pode ver.
    private IQueryable<Guid> ComRespostaSim(Guid[] comprovantes, string dadoCodigo) =>
        _dbContext.Database.SqlQuery<Guid>($"""
            SELECT inscricao_id AS "Value"
            FROM selecao.comprovantes_inscricao
            WHERE id = ANY({comprovantes})
              AND (respostas -> {dadoCodigo} = 'true'::jsonb OR derivados -> {dadoCodigo} = 'true'::jsonb)
            """);

    /// <summary>A ordem que dá o número público do comprovante: o instante da emissão e, no empate, o identificador.</summary>
    private static IOrderedQueryable<ComprovanteInscricao> EmOrdemDeEmissao(IQueryable<ComprovanteInscricao> comprovantes) =>
        comprovantes.OrderBy(static c => c.Instante).ThenBy(static c => c.Id);

    private static IReadOnlyList<string>? CodigosDoCurso(
        Guid ofertaCursoId,
        (Guid? Oferta, IReadOnlyList<ModalidadeDeConcorrencia>? Modalidades) primeira,
        (Guid? Oferta, IReadOnlyList<ModalidadeDeConcorrencia>? Modalidades) segunda)
    {
        IReadOnlyList<ModalidadeDeConcorrencia>? modalidades = primeira.Oferta == ofertaCursoId ? primeira.Modalidades
            : segunda.Oferta == ofertaCursoId ? segunda.Modalidades
            : null;

        return modalidades is null ? null : [.. modalidades.Select(static modalidade => modalidade.Codigo)];
    }
}
