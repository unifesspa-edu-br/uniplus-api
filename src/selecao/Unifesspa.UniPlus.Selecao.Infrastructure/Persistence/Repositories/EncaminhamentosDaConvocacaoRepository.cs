namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class EncaminhamentosDaConvocacaoRepository(UniPlusDbContext contexto) : IEncaminhamentosDaConvocacaoRepository
{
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

    public async Task<IReadOnlyDictionary<Guid, int>> ContarPessoasPorBancaAsync(
        Guid chamadaId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken) =>
        await contexto.EncaminhamentosDaConvocacao
            .Where(encaminhamento => encaminhamento.ChamadaId == chamadaId && bancas.Contains(encaminhamento.BancaId))
            .GroupBy(static encaminhamento => encaminhamento.BancaId)
            .Select(static daBanca => new { Banca = daBanca.Key, Pessoas = daBanca.Count() })
            .ToDictionaryAsync(static daBanca => daBanca.Banca, static daBanca => daBanca.Pessoas, cancellationToken).ConfigureAwait(false);
}
