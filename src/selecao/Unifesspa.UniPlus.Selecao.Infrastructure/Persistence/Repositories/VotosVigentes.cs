namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>Os votos que valem e as votações devolvidas, para compor as consultas. Nada se decifra.</summary>
internal static class VotosVigentes
{
    internal static IQueryable<VotoDaAvaliacao> Todos(UniPlusDbContext contexto) =>
        VotoVigente.Entre(contexto.VotosDaAvaliacao, Devolvidas(contexto));

    /// <summary>As votações encerradas cuja decisão foi devolvida, com o parecer dela ou ainda sem ele.</summary>
    internal static IQueryable<VotacaoDaAvaliacao> Devolvidas(UniPlusDbContext contexto)
    {
        IQueryable<DevolucaoDaAvaliacao> devolucoes = contexto.DevolucoesDaAvaliacao;
        IQueryable<ParecerDaBanca> pareceres = contexto.PareceresDaBanca;
        return contexto.VotacoesDaAvaliacao.Where(votacao => devolucoes.Any(devolucao => devolucao.AvaliacaoId == votacao.AvaliacaoId
            && (devolucao.VotacaoId == votacao.Id
                || pareceres.Any(parecer => parecer.Id == devolucao.ParecerId && parecer.VotacaoId == votacao.Id))));
    }
}
