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

    /// <param name="calculo">O cálculo, com as participações da inscrição, as edições e as eliminações delas carregadas.</param>
    /// <exception cref="ArgumentException">A inscrição não participa do cálculo.</exception>
    /// <exception cref="InvalidOperationException">O cálculo veio sem as edições ou sem as eliminações.</exception>
    public static SituacaoDaPessoaNoCalculo De(CalculoDaClassificacao calculo, Guid inscricaoId) =>
        DasPessoas(calculo, [inscricaoId]) is [var pessoa]
            ? pessoa
            : throw new ArgumentException("A inscrição não participa do cálculo.", nameof(inscricaoId));

    /// <returns>A situação de cada inscrição informada que participa do cálculo; as que não participam ficam de fora.</returns>
    /// <param name="calculo">O cálculo, carregado como em <see cref="De"/>.</param>
    /// <param name="inscricaoIds">As inscrições cuja situação se quer.</param>
    public static IReadOnlyList<SituacaoDaPessoaNoCalculo> DasPessoas(CalculoDaClassificacao calculo, IReadOnlyCollection<Guid> inscricaoIds)
    {
        ArgumentNullException.ThrowIfNull(calculo);
        HashSet<Guid> pedidas = [.. inscricaoIds];
        return [.. calculo.Ofertas.SelectMany(static oferta => oferta.Participacoes)
            .Where(participacao => pedidas.Contains(participacao.InscricaoId))
            .GroupBy(static participacao => participacao.InscricaoId)
            .Select(participacoes => Da(calculo.Id, participacoes.Key, [.. participacoes]))];
    }

    private static SituacaoDaPessoaNoCalculo Da(Guid calculoId, Guid inscricaoId, ParticipacaoNoCalculo[] participacoes)
    {
        ExigirEdicoesEEliminacoes(participacoes);
        return new(calculoId, inscricaoId, SentidoDe(participacoes),
            participacoes.SelectMany(static participacao => participacao.Edicoes).SelectMany(CausasDa).ToFrozenSet());
    }

    /// <param name="participacoes">Todas as participações de uma inscrição no cálculo.</param>
    internal static SentidoDoMotivo SentidoDe(IEnumerable<ParticipacaoNoCalculo> participacoes) =>
        participacoes.All(static participacao => participacao.Situacao == SituacaoDaParticipacao.Eliminada)
            ? SentidoDoMotivo.Desfavoravel
            : SentidoDoMotivo.Favoravel;

    // Quem foi eliminado numa oferta tem causa. Sem ela, o cálculo veio pela metade, e pessoas com causas diferentes pareceriam iguais.
    private static void ExigirEdicoesEEliminacoes(ParticipacaoNoCalculo[] participacoes)
    {
        if (participacoes.Any(static participacao =>
            participacao.Situacao == SituacaoDaParticipacao.Eliminada && !participacao.Edicoes.SelectMany(CausasDa).Any()))
            throw new InvalidOperationException("O cálculo precisa vir com as edições e as eliminações de cada participação.");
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
