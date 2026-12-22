namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que um cálculo da classificação concluiu sobre uma pessoa candidata, considerando todas as ofertas de curso que ela escolheu.</summary>
public sealed class SituacaoDaPessoaNoCalculo
{
    private SituacaoDaPessoaNoCalculo(Guid calculoId, Guid inscricaoId, SentidoDoMotivo sentido, IReadOnlySet<CausaDaEliminacao> causas) =>
        (CalculoId, InscricaoId, Sentido, Causas) = (calculoId, inscricaoId, sentido, causas);

    public Guid CalculoId { get; }
    public Guid InscricaoId { get; }

    /// <summary>Desfavorável só para quem foi eliminado em todas as ofertas de curso em que participa.</summary>
    public SentidoDoMotivo Sentido { get; }

    /// <summary>As causas de todas as edições do ENEM, em todas as ofertas. Quem tem o sentido favorável também pode ter alguma.</summary>
    public IReadOnlySet<CausaDaEliminacao> Causas { get; }

    /// <param name="calculo">O cálculo, com todas as participações da inscrição carregadas.</param>
    /// <exception cref="ArgumentException">A inscrição não participa do cálculo.</exception>
    public static SituacaoDaPessoaNoCalculo De(CalculoDaClassificacao calculo, Guid inscricaoId)
    {
        ArgumentNullException.ThrowIfNull(calculo);
        ParticipacaoNoCalculo[] participacoes = [.. calculo.Ofertas.SelectMany(static oferta => oferta.Participacoes)
            .Where(participacao => participacao.InscricaoId == inscricaoId)];
        if (participacoes.Length == 0)
            throw new ArgumentException("A inscrição não participa do cálculo.", nameof(inscricaoId));
        bool eliminadaEmTodas = participacoes.All(static participacao => participacao.Situacao == SituacaoDaParticipacao.Eliminada);
        return new(calculo.Id, inscricaoId, eliminadaEmTodas ? SentidoDoMotivo.Desfavoravel : SentidoDoMotivo.Favoravel,
            participacoes.SelectMany(static participacao => participacao.Edicoes).SelectMany(CausasDa).ToFrozenSet());
    }

    // A regra de falta também atinge a edição sem resultado, mas a causa que se informa é não ter resultado.
    private static IEnumerable<CausaDaEliminacao> CausasDa(EdicaoComparadaNaNota edicao) => edicao.Situacao switch
    {
        SituacaoDaEdicaoComparada.SemResultado => [new(SituacaoDaEdicaoComparada.SemResultado, null)],
        SituacaoDaEdicaoComparada.Eliminada => edicao.Eliminacoes.Select(static eliminacao =>
            new CausaDaEliminacao(SituacaoDaEdicaoComparada.Eliminada, eliminacao.PosicaoDaRegra)),
        _ => [],
    };
}
