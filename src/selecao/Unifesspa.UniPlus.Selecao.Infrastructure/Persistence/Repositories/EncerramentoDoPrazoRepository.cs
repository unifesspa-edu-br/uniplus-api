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
        DeInscricaoNaoCancelada(EnviosDeFormulario.Enviados(contexto.PreenchimentosDoFormulario));

    private IQueryable<PreenchimentoDoFormularioRecord> EnviadosPelasConvocacoes() =>
        DeInscricaoNaoCancelada(contexto.PreenchimentosDoFormulario.DasConvocacoes()
            .Where(static p => p.Situacao == SituacaoDoPreenchimento.Enviado));

    private IQueryable<PreenchimentoDoFormularioRecord> DeInscricaoNaoCancelada(IQueryable<PreenchimentoDoFormularioRecord> preenchimentos) =>
        from preenchimento in preenchimentos
        join inscricao in contexto.Inscricoes on preenchimento.InscricaoId equals inscricao.Id
        where inscricao.Situacao != SituacaoInscricao.Cancelada
        select preenchimento;

    public async Task<IReadOnlyList<Guid>> ListarProcessosAsync(CancellationToken cancellationToken) =>
        await (from preenchimento in Enviados()
               join inscricao in contexto.Inscricoes on preenchimento.InscricaoId equals inscricao.Id
               join processo in contexto.ProcessosSeletivos on inscricao.ProcessoSeletivoId equals processo.Id
               select inscricao.ProcessoSeletivoId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListarPreenchimentosAsync(
        Guid processoId, string formulario, DateTimeOffset fim, int limite, CancellationToken cancellationToken) =>
        await (from preenchimento in Enviados()
               join inscricao in contexto.Inscricoes on preenchimento.InscricaoId equals inscricao.Id
               where inscricao.ProcessoSeletivoId == processoId && preenchimento.FormularioCodigo == formulario
                   && preenchimento.PrazoEncerradoNoFim != fim
               orderby preenchimento.Id
               select preenchimento.Id).Take(limite).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListarProcessosDasConvocacoesAsync(CancellationToken cancellationToken) =>
        await (from preenchimento in EnviadosPelasConvocacoes()
               join inscricao in contexto.Inscricoes on preenchimento.InscricaoId equals inscricao.Id
               join processo in contexto.ProcessosSeletivos on inscricao.ProcessoSeletivoId equals processo.Id
               where preenchimento.PrazoEncerradoNoFim == null
               select inscricao.ProcessoSeletivoId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<bool> TemEnvioDeConvocacaoAsync(
        Guid processoId, string formulario, DateTimeOffset fim, CancellationToken cancellationToken) =>
        PendentesDasConvocacoes(processoId, formulario).AnyAsync(p => p.EnviadoEm <= fim, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListarPreenchimentosDasConvocacoesAsync(
        Guid processoId, string formulario, IReadOnlyCollection<Guid> convocacoes, int limite, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(convocacoes);
        Guid?[] ids = [.. convocacoes];
        return await PendentesDasConvocacoes(processoId, formulario).Where(p => ids.Contains(p.ConvocacaoId))
            .OrderBy(static p => p.Id).Select(static p => p.Id).Take(limite).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private IQueryable<PreenchimentoDoFormularioRecord> PendentesDasConvocacoes(Guid processoId, string formulario) =>
        from preenchimento in EnviadosPelasConvocacoes()
        join inscricao in contexto.Inscricoes on preenchimento.InscricaoId equals inscricao.Id
        where inscricao.ProcessoSeletivoId == processoId && preenchimento.FormularioCodigo == formulario
            && preenchimento.PrazoEncerradoNoFim == null
        select preenchimento;

    public async Task<ContextoDoEncerramento?> ObterAsync(Guid preenchimentoId, CancellationToken cancellationToken)
    {
        PreenchimentoDoFormularioRecord? preenchimento = await Enviados().SingleOrDefaultAsync(p => p.Id == preenchimentoId, cancellationToken).ConfigureAwait(false)
            ?? await EnviadosPelasConvocacoes().SingleOrDefaultAsync(p => p.Id == preenchimentoId, cancellationToken).ConfigureAwait(false);
        if (preenchimento is null)
            return null;
        var inscricao = await contexto.Inscricoes.Where(i => i.Id == preenchimento.InscricaoId)
            .Select(i => new { i.Revisao, i.ProcessoSeletivoId }).SingleAsync(cancellationToken).ConfigureAwait(false);
        List<ApresentacaoDeDocumento> documentos = await contexto.ApresentacoesDeDocumento.Where(d => d.PreenchimentoId == preenchimentoId).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<ArquivoDaApresentacao> arquivos = await ArquivosDosAsync(documentos, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DocumentoDoComprovante> itens = await UltimoComprovanteAsync(preenchimento, cancellationToken).ConfigureAwait(false);
        return new(preenchimento.InscricaoId, inscricao.ProcessoSeletivoId, preenchimento.FormularioCodigo!, inscricao.Revisao,
            preenchimento.PrazoEncerradoNoFim, documentos, arquivos, itens)
        {
            ConvocacaoId = preenchimento.ConvocacaoId,
        };
    }

    private Task<List<ArquivoDaApresentacao>> ArquivosDosAsync(List<ApresentacaoDeDocumento> documentos, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. documentos.Select(d => d.Id)];
        return contexto.ArquivosDaApresentacao.Where(a => a.ApresentacaoId != null && ids.Contains(a.ApresentacaoId.Value)).ToListAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<DocumentoDoComprovante>> UltimoComprovanteAsync(
        PreenchimentoDoFormularioRecord preenchimento, CancellationToken cancellationToken)
    {
        ComprovanteInscricao? comprovante = await ComprovantesDo(preenchimento)
            .OrderByDescending(c => c.Instante).ThenByDescending(c => c.Id).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return comprovante?.Documentos ?? throw new InvalidOperationException("O preenchimento enviado não tem comprovante.");
    }

    private IQueryable<ComprovanteInscricao> ComprovantesDo(PreenchimentoDoFormularioRecord preenchimento)
    {
        IQueryable<ComprovanteInscricao> emitidos = contexto.ComprovantesInscricao.AsNoTracking()
            .Where(c => c.InscricaoId == preenchimento.InscricaoId);
        return preenchimento.ConvocacaoId is { } convocacao
            ? emitidos.Where(c => c.ConvocacaoId == convocacao && c.FormularioCodigo == preenchimento.FormularioCodigo)
            : emitidos.DaInscricao();
    }

    public void MarcarEncerrado(Guid preenchimentoId, DateTimeOffset fim) =>
        contexto.PreenchimentosDoFormulario.Local.Single(p => p.Id == preenchimentoId).PrazoEncerradoNoFim = fim;
}
