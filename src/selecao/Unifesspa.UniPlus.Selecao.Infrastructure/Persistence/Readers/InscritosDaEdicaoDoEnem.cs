namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>
/// As inscrições enviadas que escolheram uma edição do ENEM: a edição é a resposta do dado
/// <c>EDICOES_DO_ENEM</c> da própria inscrição, então a consulta não depende de nenhuma tabela nova.
/// </summary>
public sealed class InscritosDaEdicaoDoEnem : IInscritosDaEdicaoDoEnem
{
    private readonly UniPlusDbContext _context;
    private readonly IUniPlusEncryptionService _encryption;

    public InscritosDaEdicaoDoEnem(UniPlusDbContext context, IUniPlusEncryptionService encryption)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(encryption);

        _context = context;
        _encryption = encryption;
    }

    public async Task<IReadOnlyList<InscritoDaEdicao>> ListarAsync(
        Guid processoSeletivoId, string edicaoCodigo, CancellationToken cancellationToken = default)
    {
        var inscritos = await DaEdicao(_context, processoSeletivoId, edicaoCodigo)
            .Select(i => new { i.Id, i.CpfIndice, i.OfertaCursoId, i.OfertaCursoSegundaOpcaoId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. inscritos.Select(static i => new InscritoDaEdicao(
            i.Id,
            IndiceCegoDoCpf.De(i.CpfIndice),
            [.. new[] { i.OfertaCursoId, i.OfertaCursoSegundaOpcaoId }.OfType<Guid>().Distinct()]))];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ListarIdsDasInscricoesAsync(
        Guid processoSeletivoId, string edicaoCodigo, CancellationToken cancellationToken = default) =>
        await DaEdicao(_context, processoSeletivoId, edicaoCodigo)
            .OrderBy(i => i.Id)
            .Select(i => i.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListarCpfsDasInscricoesAsync(
        IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ConferirOLimiteDeUmaParte(inscricaoIds);
        if (inscricaoIds.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. inscricaoIds];
        Dictionary<Guid, string> cpfs = await CpfDaInscricao.LerAsync(
            _context.RespostasDaInscricao.Where(r => ids.Contains(r.InscricaoId)), _encryption, cancellationToken).ConfigureAwait(false);
        return [.. cpfs.Values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    public async Task<IReadOnlyList<IndiceCegoDoCpf>> ListarIndicesDasInscricoesAsync(
        IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ConferirOLimiteDeUmaParte(inscricaoIds);
        if (inscricaoIds.Count == 0)
        {
            return [];
        }
        Guid[] ids = [.. inscricaoIds];
        List<byte[]> indices = await _context.Inscricoes.AsNoTracking().Where(i => ids.Contains(i.Id))
            .Select(i => i.CpfIndice).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. indices.Select(static indice => IndiceCegoDoCpf.De(indice))];
    }

    private static void ConferirOLimiteDeUmaParte(IReadOnlyCollection<Guid> inscricaoIds)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        if (inscricaoIds.Count > GeracaoDeEnvioAoInep.LimiteDeInscricoesPorParte)
        {
            throw new ArgumentException($"A parte deve ter no máximo {GeracaoDeEnvioAoInep.LimiteDeInscricoesPorParte} inscrições.", nameof(inscricaoIds));
        }
    }

    internal static IQueryable<InscricaoRecord> DaEdicao(UniPlusDbContext context, Guid processoSeletivoId, string edicaoCodigo)
    {
        IQueryable<RespostaDaInscricaoRecord> edicoes = EdicoesEscolhidas(context.RespostasDaInscricao);
        return context.Inscricoes
            .AsNoTracking()
            .Where(i => i.ProcessoSeletivoId == processoSeletivoId
                && i.Situacao == SituacaoInscricao.Enviada
                && edicoes.Any(r => r.InscricaoId == i.Id
                    && r.ValorCodigo == edicaoCodigo));
    }

    internal static IQueryable<RespostaDaInscricaoRecord> EdicoesEscolhidas(IQueryable<RespostaDaInscricaoRecord> respostas) =>
        respostas.Where(r => r.OcorrenciaId == null && r.RecursoId == null && r.DadoCodigo == EdicaoDoEnem.Dado);
}
