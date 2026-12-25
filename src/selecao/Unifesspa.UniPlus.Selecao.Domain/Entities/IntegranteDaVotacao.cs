namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um período em que alguém ocupou um lugar da banca durante a votação, tenha ou não votado. Quem saiu antes do encerramento
/// também fica registrado. Não se altera nem se exclui.
/// </summary>
public sealed class IntegranteDaVotacao : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid VotacaoId { get; private init; }

    /// <summary>
    /// O lugar ocupado; o do voto, quando a pessoa votou. Quem substituiu o vice que exercia a presidência e não votou fica no
    /// lugar da presidência, salvo quando o vice votou por ele.
    /// </summary>
    public Guid LugarId { get; private init; }

    public Guid DesignacaoId { get; private init; }
    public bool Votou { get; private init; }
    public DateTimeOffset IntegrouDe { get; private init; }
    public DateTimeOffset IntegrouAte { get; private init; }

    private IntegranteDaVotacao() { }

    /// <param name="votacaoId">A votação encerrada.</param>
    /// <param name="ocupacao">O lugar, a designação e o período da ocupação.</param>
    /// <param name="votou">Se o voto que conta no lugar foi dado nesta ocupação.</param>
    public static IntegranteDaVotacao Criar(Guid votacaoId, LugarOcupado ocupacao, bool votou)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(votacaoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(ocupacao);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ocupacao.IntegrouDe, ocupacao.IntegrouAte, nameof(ocupacao));
        return new()
        {
            Id = Guid.CreateVersion7(),
            VotacaoId = votacaoId,
            LugarId = ocupacao.LugarId,
            DesignacaoId = ocupacao.DesignacaoId,
            Votou = votou,
            IntegrouDe = JanelaDeTempo.EmUtc(ocupacao.IntegrouDe)!.Value,
            IntegrouAte = JanelaDeTempo.EmUtc(ocupacao.IntegrouAte)!.Value,
        };
    }
}
