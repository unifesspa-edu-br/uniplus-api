namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// Grava o voto e o encerramento, que só acrescentam registros. A avaliação bloqueada impede outro voto ou encerramento ao mesmo
/// tempo.
/// </summary>
public sealed class GravacaoDaVotacao(IVotacoesDaAvaliacaoRepository votacoes, IUnitOfWork unidade)
{
    internal async Task GravarAsync(VotoRegistrado voto, CancellationToken cancellationToken)
    {
        await votacoes.AdicionarAsync(voto, cancellationToken).ConfigureAwait(false);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
    }

    internal async Task GravarAsync(VotacaoDaAvaliacao votacao, CancellationToken cancellationToken)
    {
        await votacoes.AdicionarAsync(votacao, cancellationToken).ConfigureAwait(false);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
    }
}
