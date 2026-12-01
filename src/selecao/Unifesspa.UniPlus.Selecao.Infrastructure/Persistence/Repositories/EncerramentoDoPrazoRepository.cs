namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class EncerramentoDoPrazoRepository(UniPlusDbContext contexto) : IEncerramentoDoPrazoRepository
{
    private IQueryable<PreenchimentoDoFormularioRecord> Enviados() =>
        from preenchimento in contexto.PreenchimentosDoFormulario
        join inscricao in contexto.Inscricoes on preenchimento.InscricaoId equals inscricao.Id
        where preenchimento.Situacao == SituacaoDoPreenchimento.Enviado
            && preenchimento.Motivo == MotivoDoPreenchimento.Formulario && preenchimento.RecursoId == null
            && inscricao.Situacao != SituacaoInscricao.Cancelada
        select preenchimento;

    public async Task<IReadOnlyList<Guid>> ListarProcessosAsync(CancellationToken cancellationToken) =>
        await (from preenchimento in Enviados()
               join inscricao in contexto.Inscricoes on preenchimento.InscricaoId equals inscricao.Id
               select inscricao.ProcessoSeletivoId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListarPreenchimentosAsync(
        Guid processoId, string formulario, DateTimeOffset fim, int limite, CancellationToken cancellationToken) =>
        await (from preenchimento in Enviados()
               join inscricao in contexto.Inscricoes on preenchimento.InscricaoId equals inscricao.Id
               where inscricao.ProcessoSeletivoId == processoId && preenchimento.FormularioCodigo == formulario
                   && preenchimento.PrazoEncerradoNoFim != fim
               orderby preenchimento.Id
               select preenchimento.Id).Take(limite).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<ContextoDoEncerramento?> ObterAsync(Guid preenchimentoId, CancellationToken cancellationToken)
    {
        PreenchimentoDoFormularioRecord? preenchimento = await Enviados().SingleOrDefaultAsync(p => p.Id == preenchimentoId, cancellationToken).ConfigureAwait(false);
        if (preenchimento is null)
            return null;
        var inscricao = await contexto.Inscricoes.Where(i => i.Id == preenchimento.InscricaoId)
            .Select(i => new { i.Revisao, i.ProcessoSeletivoId }).SingleAsync(cancellationToken).ConfigureAwait(false);
        List<ApresentacaoDeDocumento> documentos = await contexto.ApresentacoesDeDocumento.Where(d => d.PreenchimentoId == preenchimentoId).ToListAsync(cancellationToken).ConfigureAwait(false);
        Guid[] ids = [.. documentos.Select(d => d.Id)];
        List<ArquivoDaApresentacao> arquivos = await contexto.ArquivosDaApresentacao.Where(a => a.ApresentacaoId != null && ids.Contains(a.ApresentacaoId.Value)).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DocumentoDoComprovante> itens = await UltimoComprovanteAsync(preenchimento.InscricaoId, cancellationToken).ConfigureAwait(false);
        return new(preenchimento.InscricaoId, inscricao.ProcessoSeletivoId, preenchimento.FormularioCodigo!, inscricao.Revisao,
            preenchimento.PrazoEncerradoNoFim, documentos, arquivos, itens);
    }

    private async Task<IReadOnlyList<DocumentoDoComprovante>> UltimoComprovanteAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        ComprovanteInscricao? comprovante = await contexto.ComprovantesInscricao.AsNoTracking().Where(c => c.InscricaoId == inscricaoId)
            .OrderByDescending(c => c.Instante).ThenByDescending(c => c.Id).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return comprovante?.Documentos ?? throw new InvalidOperationException("O preenchimento enviado não tem comprovante.");
    }

    public void MarcarEncerrado(Guid preenchimentoId, DateTimeOffset fim) =>
        contexto.PreenchimentosDoFormulario.Local.Single(p => p.Id == preenchimentoId).PrazoEncerradoNoFim = fim;
}
