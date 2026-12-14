namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class ConsultasDaInscricaoDoDono : IConsultasDaInscricaoDoDono
{
    private readonly UniPlusDbContext _dbContext;
    private readonly CalculadorDoIndiceCegoDoCpf _indiceDoCpf;
    private readonly MontagemDaInscricaoGravada _montagem;

    public ConsultasDaInscricaoDoDono(UniPlusDbContext dbContext, IUniPlusEncryptionService encryption, CalculadorDoIndiceCegoDoCpf indiceDoCpf, RespostasCifradasLidas cifrasLidas)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(encryption);
        ArgumentNullException.ThrowIfNull(indiceDoCpf);
        ArgumentNullException.ThrowIfNull(cifrasLidas);
        _dbContext = dbContext;
        _indiceDoCpf = indiceDoCpf;
        _montagem = new MontagemDaInscricaoGravada(dbContext, new TraducaoDaInscricao(new ValorGravadoDaResposta(encryption, cifrasLidas)));
    }

    public async Task<IReadOnlyList<string>> ObterContasPorProcessoECpfAsync(
        Guid processoSeletivoId, Cpf cpf, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cpf);
        byte[] indice = await _indiceDoCpf.ComputarAsync(cpf.Valor, cancellationToken).ConfigureAwait(false);
        return await _dbContext.Inscricoes.AsNoTracking()
            .Where(r => r.ProcessoSeletivoId == processoSeletivoId && r.CpfIndice.SequenceEqual(indice))
            .Select(static r => r.ContaId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<DonoDaInscricao?> ObterDonoDaAtivaPorProcessoECpfAsync(Guid processoSeletivoId, Cpf cpf, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cpf);
        byte[] indice = await _indiceDoCpf.ComputarAsync(cpf.Valor, cancellationToken).ConfigureAwait(false);
        return await AtivasPorProcessoECpf(_dbContext, processoSeletivoId, indice).AsNoTracking()
            .Select(static r => new DonoDaInscricao(r.Id, r.ContaId)).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<DonoDaInscricao?> ObterDonoDaUltimaPorProcessoECpfAsync(
        Guid processoSeletivoId, Cpf cpf, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cpf);
        byte[] indice = await _indiceDoCpf.ComputarAsync(cpf.Valor, cancellationToken).ConfigureAwait(false);
        return await UltimasPorProcessoECpf(processoSeletivoId, indice).AsNoTracking()
            .Select(static r => new DonoDaInscricao(r.Id, r.ContaId)).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<string?> ObterContaPorIdECpfAsync(Guid id, Cpf cpf, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cpf);
        byte[] indice = await _indiceDoCpf.ComputarAsync(cpf.Valor, cancellationToken).ConfigureAwait(false);
        return await _dbContext.Inscricoes.AsNoTracking()
            .Where(r => r.Id == id && r.CpfIndice.SequenceEqual(indice))
            .Select(static r => r.ContaId).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<Inscricao?> ObterPorIdECpfEContaAsync(Guid id, Cpf cpf, string contaId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cpf);
        byte[] indice = await _indiceDoCpf.ComputarAsync(cpf.Valor, cancellationToken).ConfigureAwait(false);
        InscricaoRecord? record = await _dbContext.Inscricoes
            .FirstOrDefaultAsync(r => r.Id == id && r.CpfIndice.SequenceEqual(indice) && r.ContaId == contaId, cancellationToken)
            .ConfigureAwait(false);
        return record is null ? null : (await _montagem.MontarAsync(record, cancellationToken).ConfigureAwait(false)).Inscricao;
    }

    public async Task<IReadOnlyList<InscricaoNaListaDoDono>> ObterTodasPorCpfEContaAsync(Cpf cpf, string contaId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cpf);
        byte[] indice = await _indiceDoCpf.ComputarAsync(cpf.Valor, cancellationToken).ConfigureAwait(false);
        List<InscricaoRecord> records = await _dbContext.Inscricoes.AsNoTracking().Where(r => r.CpfIndice.SequenceEqual(indice) && r.ContaId == contaId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return records.Select(static r => new InscricaoNaListaDoDono(r.Id, r.ProcessoSeletivoId,
            TraducaoDaInscricao.Estado(r), r.VersaoFormularioId, TraducaoDaInscricao.Opcoes(r))).ToList();
    }

    public async Task<bool> ExisteArquivoDoDonoAsync(Guid arquivoId, Guid processoSeletivoId, Cpf cpf, string contaId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cpf);
        byte[] indice = await _indiceDoCpf.ComputarAsync(cpf.Valor, cancellationToken).ConfigureAwait(false);
        DbSet<ArquivoDaApresentacao> arquivos = _dbContext.ArquivosDaApresentacao;
        return await _dbContext.Inscricoes.AsNoTracking().AnyAsync(r => r.ProcessoSeletivoId == processoSeletivoId
            && r.CpfIndice.SequenceEqual(indice) && r.ContaId == contaId
            && arquivos.Any(a => a.Id == arquivoId && a.InscricaoId == r.Id), cancellationToken).ConfigureAwait(false);
    }

    private IQueryable<InscricaoRecord> UltimasPorProcessoECpf(Guid processoSeletivoId, byte[] indice) =>
        _dbContext.Inscricoes.Where(r => r.ProcessoSeletivoId == processoSeletivoId && r.CpfIndice.SequenceEqual(indice))
            .OrderBy(r => r.Situacao == SituacaoInscricao.Cancelada)
            .ThenByDescending(r => r.CanceladaEm).ThenByDescending(r => r.Id);

    internal static IQueryable<InscricaoRecord> AtivasPorProcessoECpf(UniPlusDbContext dbContext, Guid processoSeletivoId, byte[] indice) =>
        dbContext.Inscricoes.Where(r => r.ProcessoSeletivoId == processoSeletivoId
            && r.Situacao != SituacaoInscricao.Cancelada && r.CpfIndice.SequenceEqual(indice));
}
