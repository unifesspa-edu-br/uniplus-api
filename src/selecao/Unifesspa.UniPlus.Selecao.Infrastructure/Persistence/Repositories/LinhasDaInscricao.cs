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

    /// <summary>Só as linhas de uma das inscrições lidas juntas.</summary>
    public LinhasDaInscricao DaInscricao(Guid inscricaoId) => new(
        [.. Respostas.Where(r => r.InscricaoId == inscricaoId)], [.. Enderecos.Where(e => e.InscricaoId == inscricaoId)],
        [.. Ocorrencias.Where(o => o.InscricaoId == inscricaoId)], [.. Aceites.Where(a => a.InscricaoId == inscricaoId)],
        [.. Preenchimentos.Where(p => p.InscricaoId == inscricaoId)]);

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
            .Where(p => inscricoes.Contains(p.InscricaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(respostas, enderecos, ocorrencias, aceites, preenchimentos);
    }

    internal static IQueryable<Guid> PreenchimentosParaLer(
        IQueryable<PreenchimentoDoFormularioRecord> preenchimentos, IReadOnlyCollection<Guid> inscricoes) =>
        preenchimentos.Where(p => inscricoes.Contains(p.InscricaoId)
            && p.Motivo == MotivoDoPreenchimento.Formulario && p.RecursoId == null).Select(p => p.Id);

    internal static IQueryable<RespostaDaInscricaoRecord> RespostasParaLer(
        IQueryable<RespostaDaInscricaoRecord> respostas, IReadOnlyCollection<Guid> inscricoes, IQueryable<Guid> preenchimentos) =>
        respostas.Where(r => inscricoes.Contains(r.InscricaoId) && preenchimentos.Contains(r.PreenchimentoId));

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
