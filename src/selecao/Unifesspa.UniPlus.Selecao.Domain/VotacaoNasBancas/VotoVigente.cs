namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// A única regra que diz qual voto ainda vale sobre o cadastro: o de votação posterior à última devolvida. A devolução desfaz os votos
/// dela e das anteriores, e o voto da votação seguinte vale mesmo antes de ela encerrar.
/// </summary>
public static class VotoVigente
{
    /// <summary>Os votos vigentes, em memória ou no banco.</summary>
    /// <param name="todos">Todos os registros de voto das avaliações envolvidas.</param>
    /// <param name="devolvidas">As votações encerradas cuja decisão foi devolvida.</param>
    public static IQueryable<VotoDaAvaliacao> Entre(IQueryable<VotoDaAvaliacao> todos, IQueryable<VotacaoDaAvaliacao> devolvidas) =>
        from voto in todos
        where !devolvidas.Any(devolvida => devolvida.AvaliacaoId == voto.AvaliacaoId && devolvida.Numero >= voto.NumeroDaVotacao)
        select voto;
}
