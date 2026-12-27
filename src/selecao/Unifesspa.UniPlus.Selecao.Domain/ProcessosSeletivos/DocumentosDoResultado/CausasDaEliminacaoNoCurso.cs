namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Por que a pessoa foi eliminada no curso, pelas causas que o cálculo apurou. Usada quando não há motivo de parecer.</summary>
/// <param name="Causas">O texto de cada causa, sem repetição e na ordem em que se mostram.</param>
public sealed record CausasDaEliminacaoNoCurso(IReadOnlyList<string> Causas) : ExplicacaoDaEliminacao
{
    /// <summary>Sem as causas, que não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => "Causas da eliminação no curso";

    /// <param name="participacao">A participação de quem foi eliminado no curso, com as edições carregadas.</param>
    /// <param name="avaliacao">A avaliação da versão publicada que o cálculo usou.</param>
    /// <exception cref="ArgumentException">Nenhuma edição tem causa, ou a avaliação não tem a regra de alguma.</exception>
    internal static CausasDaEliminacaoNoCurso Da(ParticipacaoNoCalculo participacao, AvaliacaoDeclarada avaliacao)
    {
        string[] causas = [.. CausaDaEliminacao.NaOrdemDeApresentacao(participacao.Edicoes.SelectMany(CausaDaEliminacao.Da), avaliacao)
            .Select(causa => TextosDaCausaDaEliminacao.De(causa, avaliacao))
            .Distinct(StringComparer.Ordinal)];
        return causas.Length > 0
            ? new(causas)
            : throw new ArgumentException($"A inscrição {participacao.InscricaoId} foi eliminada num curso sem regra registrada.", nameof(participacao));
    }
}
