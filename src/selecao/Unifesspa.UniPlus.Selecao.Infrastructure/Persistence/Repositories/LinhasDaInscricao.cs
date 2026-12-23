namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// As linhas filhas de uma ou mais inscrições (ADR-0141): respostas, endereços, ocorrências de grupo e aceites, uma linha
/// por valor, lidas do banco ou montadas a partir do que a inscrição declara.
/// </summary>
internal sealed record LinhasDaInscricao(
    List<RespostaDaInscricaoRecord> Respostas,
    List<EnderecoDaInscricaoRecord> Enderecos,
    List<OcorrenciaDeGrupoDaInscricaoRecord> Ocorrencias,
    List<AceiteDaInscricaoRecord> Aceites,
    List<PreenchimentoDoFormularioRecord> Preenchimentos)
{
    public static LinhasDaInscricao Vazias => new([], [], [], [], []);

    /// <summary>As linhas separadas por inscrição, percorridas uma vez só; a inscrição sem linha nenhuma fica com as listas vazias.</summary>
    public IReadOnlyDictionary<Guid, LinhasDaInscricao> PorInscricao(IEnumerable<Guid> inscricoes)
    {
        ILookup<Guid, RespostaDaInscricaoRecord> respostas = Respostas.ToLookup(static r => r.InscricaoId);
        ILookup<Guid, EnderecoDaInscricaoRecord> enderecos = Enderecos.ToLookup(static e => e.InscricaoId);
        ILookup<Guid, OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias = Ocorrencias.ToLookup(static o => o.InscricaoId);
        ILookup<Guid, AceiteDaInscricaoRecord> aceites = Aceites.ToLookup(static a => a.InscricaoId);
        ILookup<Guid, PreenchimentoDoFormularioRecord> preenchimentos = Preenchimentos.ToLookup(static p => p.InscricaoId);
        return inscricoes.ToDictionary(static id => id, id => new LinhasDaInscricao(
            [.. respostas[id]], [.. enderecos[id]], [.. ocorrencias[id]], [.. aceites[id]], [.. preenchimentos[id]]));
    }

    /// <summary>Só as linhas dos preenchimentos informados, com os registros deles.</summary>
    public LinhasDaInscricao DosPreenchimentos(IReadOnlySet<Guid> preenchimentos) => new(
        [.. Respostas.Where(r => preenchimentos.Contains(r.PreenchimentoId))], [.. Enderecos.Where(e => preenchimentos.Contains(e.PreenchimentoId))],
        [.. Ocorrencias.Where(o => preenchimentos.Contains(o.PreenchimentoId))], [.. Aceites.Where(a => preenchimentos.Contains(a.PreenchimentoId))],
        [.. Preenchimentos.Where(p => preenchimentos.Contains(p.Id))]);

    public static async Task<LinhasDaInscricao> LerInscricoesAsync(
        UniPlusDbContext dbContext, IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken, IReadOnlyCollection<string>? codigosDeRespostaOmitidos = null)
    {
        IReadOnlyCollection<string> omitidos = codigosDeRespostaOmitidos ?? [];
        IQueryable<Guid> ids = PreenchimentosParaLer(dbContext.PreenchimentosDoFormulario, inscricoes);
        List<RespostaDaInscricaoRecord> respostas = await RespostasParaLer(dbContext.RespostasDaInscricao.AsNoTracking(), inscricoes, ids)
            .Where(r => !(omitidos.Contains(r.DadoCodigo) && r.OcorrenciaId == null))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<EnderecoDaInscricaoRecord> enderecos = await EnderecosParaLer(dbContext.EnderecosDaInscricao.AsNoTracking(), inscricoes, ids).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias = await PessoasParaLer(dbContext.OcorrenciasDeGrupoDaInscricao.AsNoTracking(), inscricoes, ids).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<AceiteDaInscricaoRecord> aceites = await AceitesParaLer(dbContext.AceitesDaInscricao.AsNoTracking(), inscricoes, ids).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<PreenchimentoDoFormularioRecord> preenchimentos = await dbContext.PreenchimentosDoFormulario.AsNoTracking()
            .DaInscricao().Where(p => inscricoes.Contains(p.InscricaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(respostas, enderecos, ocorrencias, aceites, preenchimentos);
    }

    internal static IQueryable<Guid> PreenchimentosParaLer(
        IQueryable<PreenchimentoDoFormularioRecord> preenchimentos, IReadOnlyCollection<Guid> inscricoes) =>
        preenchimentos.DaInscricao().Where(p => inscricoes.Contains(p.InscricaoId)).Select(p => p.Id);

    internal static IQueryable<RespostaDaInscricaoRecord> RespostasParaLer(
        IQueryable<RespostaDaInscricaoRecord> respostas, IReadOnlyCollection<Guid> inscricoes, IQueryable<Guid> preenchimentos) =>
        respostas.Where(r => inscricoes.Contains(r.InscricaoId) && r.RecursoId == null && preenchimentos.Contains(r.PreenchimentoId));

    internal static IQueryable<EnderecoDaInscricaoRecord> EnderecosParaLer(
        IQueryable<EnderecoDaInscricaoRecord> enderecos, IReadOnlyCollection<Guid> inscricoes, IQueryable<Guid> preenchimentos) =>
        enderecos.Where(e => inscricoes.Contains(e.InscricaoId) && preenchimentos.Contains(e.PreenchimentoId));

    internal static IQueryable<OcorrenciaDeGrupoDaInscricaoRecord> PessoasParaLer(
        IQueryable<OcorrenciaDeGrupoDaInscricaoRecord> pessoas, IReadOnlyCollection<Guid> inscricoes, IQueryable<Guid> preenchimentos) =>
        pessoas.Where(p => inscricoes.Contains(p.InscricaoId) && preenchimentos.Contains(p.PreenchimentoId));

    internal static IQueryable<AceiteDaInscricaoRecord> AceitesParaLer(
        IQueryable<AceiteDaInscricaoRecord> aceites, IReadOnlyCollection<Guid> inscricoes, IQueryable<Guid> preenchimentos) =>
        aceites.Where(a => inscricoes.Contains(a.InscricaoId) && preenchimentos.Contains(a.PreenchimentoId));

    public static async Task<LinhasDaInscricao> CarregarParaGravarAsync(
        UniPlusDbContext dbContext, Guid inscricaoId, List<PreenchimentoDoFormularioRecord> preenchimentos, CancellationToken cancellationToken)
    {
        Guid[] ids = preenchimentos.Select(static p => p.Id).ToArray();
        List<RespostaDaInscricaoRecord> respostas = await RespostasParaGravar(dbContext.RespostasDaInscricao, inscricaoId, ids).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<EnderecoDaInscricaoRecord> enderecos = await EnderecosParaGravar(dbContext.EnderecosDaInscricao, inscricaoId, ids).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias = await PessoasParaGravar(dbContext.OcorrenciasDeGrupoDaInscricao, inscricaoId, ids).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<AceiteDaInscricaoRecord> aceites = await AceitesParaGravar(dbContext.AceitesDaInscricao, inscricaoId, ids).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(respostas, enderecos, ocorrencias, aceites, preenchimentos);
    }

    internal static IQueryable<RespostaDaInscricaoRecord> RespostasParaGravar(
        IQueryable<RespostaDaInscricaoRecord> respostas, Guid inscricaoId, Guid[] preenchimentos) =>
        respostas.Where(r => r.InscricaoId == inscricaoId && preenchimentos.Contains(r.PreenchimentoId));

    internal static IQueryable<EnderecoDaInscricaoRecord> EnderecosParaGravar(
        IQueryable<EnderecoDaInscricaoRecord> enderecos, Guid inscricaoId, Guid[] preenchimentos) =>
        enderecos.Where(e => e.InscricaoId == inscricaoId && preenchimentos.Contains(e.PreenchimentoId));

    internal static IQueryable<OcorrenciaDeGrupoDaInscricaoRecord> PessoasParaGravar(
        IQueryable<OcorrenciaDeGrupoDaInscricaoRecord> pessoas, Guid inscricaoId, Guid[] preenchimentos) =>
        pessoas.Where(p => p.InscricaoId == inscricaoId && preenchimentos.Contains(p.PreenchimentoId));

    internal static IQueryable<AceiteDaInscricaoRecord> AceitesParaGravar(
        IQueryable<AceiteDaInscricaoRecord> aceites, Guid inscricaoId, Guid[] preenchimentos) =>
        aceites.Where(a => a.InscricaoId == inscricaoId && preenchimentos.Contains(a.PreenchimentoId));

}
