namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class EncaminhamentosDaConvocacaoRepository(UniPlusDbContext contexto) : IEncaminhamentosDaConvocacaoRepository
{
    public async Task<IReadOnlyList<PrimeiroEnvioDaConvocacao>> ListarPrimeirosEnviosAsync(
        IReadOnlyCollection<Guid> convocacoes, CancellationToken cancellationToken) =>
        await contexto.ComprovantesInscricao.AsNoTracking()
            .Where(c => c.ConvocacaoId != null && c.FormularioCodigo != null && convocacoes.Contains(c.ConvocacaoId.Value))
            .GroupBy(c => new { c.ConvocacaoId, c.FormularioCodigo })
            .Select(g => new PrimeiroEnvioDaConvocacao(g.Key.ConvocacaoId!.Value, g.Key.FormularioCodigo!, g.Min(c => c.Instante)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public void Adicionar(EncaminhamentoDaConvocacao encaminhamento, AvaliacaoDaConvocacao avaliacao)
    {
        ArgumentNullException.ThrowIfNull(encaminhamento);
        ArgumentNullException.ThrowIfNull(avaliacao);
        contexto.EncaminhamentosDaConvocacao.Add(encaminhamento);
        contexto.AvaliacoesDaConvocacao.Add(avaliacao);
    }

    public async Task<IReadOnlySet<Guid>> ListarAnalisesJaEncaminhadasAsync(Guid convocacaoId, CancellationToken cancellationToken) =>
        await contexto.EncaminhamentosDaConvocacao.Where(encaminhamento => encaminhamento.ConvocacaoId == convocacaoId)
            .Select(encaminhamento => encaminhamento.PrimeiraBancaDaAnaliseId).ToHashSetAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<(Guid ConvocacaoId, Guid PrimeiraBancaDaAnaliseId), Guid>> ListarBancasDasConvocacoesAsync(
        IReadOnlyCollection<Guid> convocacaoIds, CancellationToken cancellationToken) =>
        await contexto.EncaminhamentosDaConvocacao
            .Where(encaminhamento => convocacaoIds.Contains(encaminhamento.ConvocacaoId))
            .Select(encaminhamento => new { encaminhamento.ConvocacaoId, encaminhamento.PrimeiraBancaDaAnaliseId, encaminhamento.BancaId })
            .ToDictionaryAsync(static lido => (lido.ConvocacaoId, lido.PrimeiraBancaDaAnaliseId), static lido => lido.BancaId, cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<Guid, int>> ContarPessoasPorBancaAsync(
        Guid chamadaId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken) =>
        await contexto.EncaminhamentosDaConvocacao
            .Where(encaminhamento => encaminhamento.ChamadaId == chamadaId && bancas.Contains(encaminhamento.BancaId))
            .GroupBy(static encaminhamento => encaminhamento.BancaId)
            .Select(static daBanca => new { Banca = daBanca.Key, Pessoas = daBanca.Count() })
            .ToDictionaryAsync(static daBanca => daBanca.Banca, static daBanca => daBanca.Pessoas, cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<EnvioAConferir>> ListarEnviosAConferirAsync(
        Guid? depoisDaConvocacaoId, int limite, CancellationToken cancellationToken)
    {
        Guid posicao = depoisDaConvocacaoId ?? Guid.Empty;
        return await (
            from preenchimento in contexto.PreenchimentosDoFormulario
            join inscricao in contexto.Inscricoes on preenchimento.InscricaoId equals inscricao.Id
            where preenchimento.Situacao == SituacaoDoPreenchimento.Enviado
                && preenchimento.ConvocacaoId != null && preenchimento.ConvocacaoId.Value.CompareTo(posicao) > 0
            select new { inscricao.ProcessoSeletivoId, preenchimento.InscricaoId, ConvocacaoId = preenchimento.ConvocacaoId!.Value })
            .Distinct().OrderBy(static envio => envio.ConvocacaoId).Take(limite)
            .Select(static envio => new EnvioAConferir(envio.ProcessoSeletivoId, envio.InscricaoId, envio.ConvocacaoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<bool> TentarExclusividadeDaConferenciaAsync(CancellationToken cancellationToken) => contexto.Database
        .SqlQueryRaw<bool>("SELECT pg_try_advisory_xact_lock(hashtext('selecao.encaminhamentos_pendentes')) AS \"Value\"")
        .SingleAsync(cancellationToken);

    public async Task<IReadOnlyList<EncaminhamentoDaConvocacao>> ListarDaInscricaoNaChamadaAsync(
        Guid inscricaoId, Guid chamadaId, CancellationToken cancellationToken) =>
        await contexto.EncaminhamentosDaConvocacao.AsNoTracking()
            .Where(e => e.InscricaoId == inscricaoId && e.ChamadaId == chamadaId)
            .OrderBy(static e => e.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
}
