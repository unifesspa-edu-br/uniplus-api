namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class DocumentoDaInscricaoRepository : IDocumentoDaInscricaoRepository
{
    private readonly UniPlusDbContext _context;

    public DocumentoDaInscricaoRepository(UniPlusDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<ApresentacaoDeDocumento?> ObterApresentacaoAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.ApresentacoesDeDocumento.FirstOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);

    public async Task<ApresentacaoDaCorrecaoPendente?> ObterDocumentoDaCorrecaoAsync(
        Guid correcaoId, Guid exigenciaId, string? membroId, CancellationToken cancellationToken = default) =>
        await _context.ApresentacoesDaCorrecaoPendente.SingleOrDefaultAsync(
            d => d.CorrecaoPendenteId == correcaoId && d.ExigenciaId == exigenciaId && d.MembroId == membroId, cancellationToken).ConfigureAwait(false);

    public async Task AdicionarDocumentoDaCorrecaoAsync(ApresentacaoDaCorrecaoPendente documento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        await _context.ApresentacoesDaCorrecaoPendente.AddAsync(documento, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ApresentacaoDaCorrecaoPendente>> ListarDocumentosDaCorrecaoAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default)
    {
        IQueryable<Guid> deConvocacao = _context.PreenchimentosDoFormulario.IdsDeConvocacao();
        IQueryable<Guid> correcoes = _context.CorrecoesPendentes
            .Where(c => c.InscricaoId == inscricaoId && !deConvocacao.Contains(c.PreenchimentoId)).Select(c => c.Id);
        return await _context.ApresentacoesDaCorrecaoPendente.AsNoTracking()
            .Where(d => correcoes.Contains(d.CorrecaoPendenteId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ApresentacaoDaCorrecaoPendente>> ListarDocumentosPorCorrecoesAsync(
        CorrecoesDaInscricao correcoes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(correcoes);
        Guid[] ids = [.. correcoes.Todas.Select(static c => c.Id)];
        return await _context.ApresentacoesDaCorrecaoPendente.AsNoTracking()
            .Where(d => ids.Contains(d.CorrecaoPendenteId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> ListarFormulariosDosPreenchimentosAsync(Guid inscricaoId, CancellationToken cancellationToken = default) =>
        await _context.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && p.FormularioCodigo != null && p.RecursoId == null)
            .ToDictionaryAsync(p => p.Id, p => p.FormularioCodigo!, cancellationToken).ConfigureAwait(false);

    public async Task<Guid?> ObterPreenchimentoAsync(Guid inscricaoId, string formularioCodigo, CancellationToken cancellationToken = default)
    {
        PreenchimentoDoFormularioRecord? novo = _context.ChangeTracker.Entries<PreenchimentoDoFormularioRecord>()
            .Where(static e => e.State == EntityState.Added)
            .Select(static e => e.Entity)
            .DaInscricao()
            .SingleOrDefault(p => p.InscricaoId == inscricaoId && p.FormularioCodigo == formularioCodigo);
        return novo?.Id ?? await _context.PreenchimentosDoFormulario.DaInscricao()
            .Where(p => p.InscricaoId == inscricaoId && p.FormularioCodigo == formularioCodigo)
            .Select(p => (Guid?)p.Id)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Guid> CriarPreenchimentoAsync(
        Guid inscricaoId, string formularioCodigo, string faseChave, Guid versaoId, DateTimeOffset agora, CancellationToken cancellationToken = default)
    {
        PreenchimentoDoFormularioRecord preenchimento = NovoPreenchimento(inscricaoId, formularioCodigo, faseChave, versaoId, agora);
        await _context.PreenchimentosDoFormulario.AddAsync(preenchimento, cancellationToken).ConfigureAwait(false);
        return preenchimento.Id;
    }

    private static PreenchimentoDoFormularioRecord NovoPreenchimento(
        Guid inscricaoId, string formularioCodigo, string faseChave, Guid versaoId, DateTimeOffset agora) => new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricaoId,
            FormularioCodigo = formularioCodigo,
            FaseChave = faseChave,
            VersaoConfiguracaoId = versaoId,
            Motivo = MotivoDoPreenchimento.Formulario,
            Situacao = SituacaoDoPreenchimento.Rascunho,
            CreatedAt = agora,
            UpdatedAt = agora,
        };

    public async Task<ApresentacaoDeDocumento?> ObterApresentacaoVigenteAsync(
        Guid inscricaoId, Guid exigenciaId, string? grupoCodigo, string? membroId, CancellationToken cancellationToken = default) =>
        await _context.ApresentacoesDeDocumento.SingleOrDefaultAsync(a => a.InscricaoId == inscricaoId && a.ExigenciaId == exigenciaId
            && a.RecursoId == null && a.GrupoCodigo == grupoCodigo && a.MembroId == membroId, cancellationToken).ConfigureAwait(false);

    public async Task<ArquivoDaApresentacao?> ObterArquivoAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.ArquivosDaApresentacao.FirstOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);

    public async Task AdicionarApresentacaoAsync(ApresentacaoDeDocumento apresentacao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(apresentacao);
        await _context.ApresentacoesDeDocumento.AddAsync(apresentacao, cancellationToken).ConfigureAwait(false);
    }

    public async Task AdicionarArquivoAsync(ArquivoDaApresentacao arquivo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        await _context.ArquivosDaApresentacao.AddAsync(arquivo, cancellationToken).ConfigureAwait(false);
    }

    public void Atualizar(ArquivoDaApresentacao arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        _context.ArquivosDaApresentacao.Update(arquivo);
    }

    public async Task RemoverArquivoAsync(ArquivoDaApresentacao arquivo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        _context.ArquivosDaApresentacao.Remove(arquivo);
        if (await TemOutrosArquivosAsync(arquivo, cancellationToken).ConfigureAwait(false)) return;
        if (arquivo.ApresentacaoId is { } apresentacaoId &&
            await _context.ApresentacoesDeDocumento.FindAsync([apresentacaoId], cancellationToken).ConfigureAwait(false) is { } apresentacao)
            _context.ApresentacoesDeDocumento.Remove(apresentacao);
        if (arquivo.ApresentacaoDaCorrecaoPendenteId is { } correcaoId &&
            await _context.ApresentacoesDaCorrecaoPendente.FindAsync([correcaoId], cancellationToken).ConfigureAwait(false) is { } correcao)
            _context.ApresentacoesDaCorrecaoPendente.Remove(correcao);
    }

    private async Task<bool> TemOutrosArquivosAsync(ArquivoDaApresentacao arquivo, CancellationToken cancellationToken)
    {
        List<Guid> removidos = [.. _context.ChangeTracker.Entries<ArquivoDaApresentacao>()
            .Where(static e => e.State == EntityState.Deleted).Select(static e => e.Entity.Id)];
        return await _context.ArquivosDaApresentacao.AnyAsync(a => !removidos.Contains(a.Id) &&
            ((arquivo.ApresentacaoId != null && a.ApresentacaoId == arquivo.ApresentacaoId) ||
             (arquivo.ApresentacaoDaCorrecaoPendenteId != null && a.ApresentacaoDaCorrecaoPendenteId == arquivo.ApresentacaoDaCorrecaoPendenteId)), cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ApresentacaoDeDocumento>> ListarApresentacoesDaInscricaoAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default)
    {
        IQueryable<Guid> deConvocacao = _context.PreenchimentosDoFormulario.IdsDeConvocacao();
        return await _context.ApresentacoesDeDocumento
            .ForaDeRecurso()
            .AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && !deConvocacao.Contains(p.PreenchimentoId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<IDocumentoDaInscricao>> ListarDocumentosDasConvocacoesAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default)
    {
        IQueryable<Guid> deConvocacao = _context.PreenchimentosDoFormulario.IdsDeConvocacao();
        List<ApresentacaoDeDocumento> apresentacoes = await _context.ApresentacoesDeDocumento.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && deConvocacao.Contains(p.PreenchimentoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        IQueryable<Guid> correcoes = _context.CorrecoesPendentes
            .Where(c => c.InscricaoId == inscricaoId && deConvocacao.Contains(c.PreenchimentoId)).Select(c => c.Id);
        List<ApresentacaoDaCorrecaoPendente> emCorrecao = await _context.ApresentacoesDaCorrecaoPendente.AsNoTracking()
            .Where(d => correcoes.Contains(d.CorrecaoPendenteId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. apresentacoes, .. emCorrecao];
    }

    public async Task<IReadOnlyList<ArquivoDaApresentacao>> ListarArquivosDaInscricaoAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default) =>
        await _context.ArquivosDaApresentacao
            .ForaDeRecurso(_context.ApresentacoesDeDocumento)
            .AsNoTracking()
            .Where(a => a.InscricaoId == inscricaoId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ArquivoDaApresentacao>> ListarArquivosParaLimpezaAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default) =>
        await _context.ArquivosDaApresentacao
            .AsNoTracking()
            .Where(a => a.InscricaoId == inscricaoId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<bool> TentarReivindicarConfirmacaoAsync(
        Guid id, string etag, DateTimeOffset agora, DateTimeOffset proximaPublicacaoEm, CancellationToken cancellationToken = default) =>
        await _context.ArquivosDaApresentacao
            .Where(a => a.Id == id && a.Situacao == SituacaoDoArquivoDoCandidato.Pendente)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(a => a.Situacao, SituacaoDoArquivoDoCandidato.EmVerificacao)
                    .SetProperty(a => a.ETag, etag.Trim())
                    .SetProperty(a => a.ConfirmadoEm, agora)
                    .SetProperty(a => a.Publicacoes, 1)
                    .SetProperty(a => a.ProximaPublicacaoEm, proximaPublicacaoEm),
                cancellationToken)
            .ConfigureAwait(false) == 1;

    public async Task<bool> TentarConcluirVerificacaoAsync(
        Guid id, SituacaoDoArquivoDoCandidato situacao, CancellationToken cancellationToken = default) =>
        await _context.ArquivosDaApresentacao
            .Where(a => a.Id == id && a.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao)
            .ExecuteUpdateAsync(setters => setters.SetProperty(a => a.Situacao, situacao), cancellationToken)
            .ConfigureAwait(false) == 1;

    public async Task DesfazerReivindicacaoAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.ArquivosDaApresentacao
            .Where(a => a.Id == id && a.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(a => a.Situacao, SituacaoDoArquivoDoCandidato.Pendente)
                    .SetProperty(a => a.ETag, (string?)null)
                    .SetProperty(a => a.ConfirmadoEm, (DateTimeOffset?)null)
                    .SetProperty(a => a.Publicacoes, 0)
                    .SetProperty(a => a.ProximaPublicacaoEm, (DateTimeOffset?)null),
                cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ArquivoDaApresentacao>> ListarEmVerificacaoParaRepublicarAsync(
        DateTimeOffset agora, int limite, CancellationToken cancellationToken = default) =>
        await _context.ArquivosDaApresentacao
            .Where(a => a.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao && a.ProximaPublicacaoEm <= agora)
            .OrderBy(a => a.ProximaPublicacaoEm)
            .ThenBy(a => a.Id)
            .Take(limite)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<bool> TentarObterExclusividadeDaReconciliacaoAsync(CancellationToken cancellationToken = default) =>
        await _context.Database
            .SqlQueryRaw<bool>("SELECT pg_try_advisory_xact_lock(hashtext('selecao.reconciliacao_da_verificacao')) AS \"Value\"")
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ArquivoPendenteVencido>> ListarPendentesVencidosAsync(
        DateTimeOffset agora, int limite, CancellationToken cancellationToken = default)
    {
        // O objeto pendente do candidato não é removido: o bucket de envio expira sozinho.
        List<Guid> ids = await _context.ArquivosDaApresentacao
            .AsNoTracking()
            .Where(PendenteVencido(agora))
            .OrderBy(a => a.ExpiraEm)
            .ThenBy(a => a.Id)
            .Take(limite)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. ids.Select(id => new ArquivoPendenteVencido(id))];
    }

    public async Task<bool> RemoverSePendenteVencidoAsync(
        Guid id, DateTimeOffset agora, CancellationToken cancellationToken = default)
    {
        var documento = await _context.ArquivosDaApresentacao
            .Where(a => a.Id == id)
            .Select(a => new { a.ApresentacaoId, a.ApresentacaoDaCorrecaoPendenteId })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return await RemocaoDoPendenteVencido.ExecutarAsync(
            _context.Database,
            ct => RemoverArquivoEApresentacaoSemArquivosAsync(id, documento?.ApresentacaoId, documento?.ApresentacaoDaCorrecaoPendenteId, agora, ct),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<int> RemoverArquivoEApresentacaoSemArquivosAsync(
        Guid id, Guid? apresentacaoId, Guid? correcaoId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        int linhasAfetadas = await _context.ArquivosDaApresentacao
            .Where(a => a.Id == id)
            .Where(PendenteVencido(agora))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        if (linhasAfetadas == 1)
            await RemoverDocumentosVaziosAsync(apresentacaoId, correcaoId, cancellationToken).ConfigureAwait(false);
        return linhasAfetadas;
    }

    private async Task RemoverDocumentosVaziosAsync(Guid? apresentacaoId, Guid? correcaoId, CancellationToken cancellationToken)
    {
        await _context.ApresentacoesDeDocumento
            .Where(p => p.Id == apresentacaoId && !_context.Set<ArquivoDaApresentacao>().Any(a => a.ApresentacaoId == p.Id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await _context.ApresentacoesDaCorrecaoPendente
            .Where(p => p.Id == correcaoId && !_context.Set<ArquivoDaApresentacao>().Any(a => a.ApresentacaoDaCorrecaoPendenteId == p.Id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AgendarLimpezaAsync(string objectKey, DateTimeOffset limparApos, CancellationToken cancellationToken = default) =>
        await _context.ArquivosAApagar.AddAsync(ArquivoAApagar.Agendar(objectKey, limparApos), cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<ArquivoAApagar>> ListarChavesVencidasAsync(
        DateTimeOffset agora, int limite, CancellationToken cancellationToken = default) =>
        await _context.ArquivosAApagar
            .AsNoTracking()
            .Where(c => c.ApagarAPartirDe <= agora)
            .OrderBy(c => c.ApagarAPartirDe)
            .ThenBy(c => c.Id)
            .Take(limite)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task RemoverChaveAgendadaAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.ArquivosAApagar.Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

    private static Expression<Func<ArquivoDaApresentacao, bool>> PendenteVencido(DateTimeOffset agora) =>
        a => a.Situacao == SituacaoDoArquivoDoCandidato.Pendente && a.ExpiraEm <= agora;
}
