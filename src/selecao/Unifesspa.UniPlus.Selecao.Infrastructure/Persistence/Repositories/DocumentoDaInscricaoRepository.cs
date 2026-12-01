namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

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

    public async Task<Guid?> ObterPreenchimentoAsync(Guid inscricaoId, string formularioCodigo, CancellationToken cancellationToken = default)
    {
        PreenchimentoDoFormularioRecord? novo = _context.ChangeTracker.Entries<PreenchimentoDoFormularioRecord>()
            .Where(static e => e.State == EntityState.Added)
            .Select(static e => e.Entity)
            .SingleOrDefault(p => p.InscricaoId == inscricaoId && p.FormularioCodigo == formularioCodigo
                && p.Motivo == MotivoDoPreenchimento.Formulario && p.RecursoId == null);
        return novo?.Id ?? await _context.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricaoId && p.FormularioCodigo == formularioCodigo
            && p.Motivo == MotivoDoPreenchimento.Formulario && p.RecursoId == null)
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

        if (!await TemOutrosArquivosAsync(arquivo.ApresentacaoId, cancellationToken).ConfigureAwait(false)
            && await _context.ApresentacoesDeDocumento.FirstOrDefaultAsync(a => a.Id == arquivo.ApresentacaoId, cancellationToken).ConfigureAwait(false) is { } apresentacao)
        {
            _context.ApresentacoesDeDocumento.Remove(apresentacao);
        }
    }

    private async Task<bool> TemOutrosArquivosAsync(Guid? apresentacaoId, CancellationToken cancellationToken)
    {
        List<Guid> removidos = [.. _context.ChangeTracker.Entries<ArquivoDaApresentacao>()
            .Where(static e => e.State == EntityState.Deleted)
            .Select(static e => e.Entity.Id)];
        return await _context.ArquivosDaApresentacao
            .AnyAsync(a => a.ApresentacaoId == apresentacaoId && !removidos.Contains(a.Id), cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ApresentacaoDeDocumento>> ListarApresentacoesDaInscricaoAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default) =>
        await _context.ApresentacoesDeDocumento
            .AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ArquivoDaApresentacao>> ListarArquivosDaInscricaoAsync(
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

        return [.. ids.Select(id => new ArquivoPendenteVencido(id, []))];
    }

    public async Task<bool> RemoverSePendenteVencidoAsync(
        Guid id, DateTimeOffset agora, Func<CancellationToken, Task> removerObjetos, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(removerObjetos);

        Guid? apresentacaoId = await _context.ArquivosDaApresentacao
            .Where(a => a.Id == id)
            .Select(a => (Guid?)a.ApresentacaoId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return await RemocaoDoPendenteVencido.ExecutarAsync(
            _context.Database,
            ct => RemoverArquivoEApresentacaoSemArquivosAsync(id, apresentacaoId, agora, ct),
            removerObjetos,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<int> RemoverArquivoEApresentacaoSemArquivosAsync(
        Guid id, Guid? apresentacaoId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        int linhasAfetadas = await _context.ArquivosDaApresentacao
            .Where(a => a.Id == id)
            .Where(PendenteVencido(agora))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        if (linhasAfetadas == 1)
        {
            await _context.ApresentacoesDeDocumento
                .Where(p => p.Id == apresentacaoId && !_context.Set<ArquivoDaApresentacao>().Any(a => a.ApresentacaoId == p.Id))
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        return linhasAfetadas;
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
