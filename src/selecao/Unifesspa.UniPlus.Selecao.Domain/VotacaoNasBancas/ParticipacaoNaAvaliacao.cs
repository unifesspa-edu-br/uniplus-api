namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O que a pessoa já fez e ainda pode fazer na votação atual de uma avaliação.</summary>
/// <param name="MeuVoto">O voto dela que conta; nulo quando não votou.</param>
/// <param name="ImpedimentosDoVoto">Por que ela não pode votar.</param>
/// <param name="ImpedimentosDoEncerramento">Por que a votação não pode ser encerrada, sem revelar empate.</param>
/// <param name="ImpedimentosDoParecer">Por que o parecer final não pode ser registrado, fora o que depende do que for enviado.</param>
public sealed record ParticipacaoNaAvaliacao(
    VotoDaAvaliacao? MeuVoto,
    IReadOnlyList<FieldError> ImpedimentosDoVoto,
    IReadOnlyList<FieldError> ImpedimentosDoEncerramento,
    IReadOnlyList<FieldError> ImpedimentosDoParecer)
{
    public bool PodeVotar => ImpedimentosDoVoto.Count == 0;

    public bool PodeEncerrar => ImpedimentosDoEncerramento.Count == 0;

    public bool PodeRegistrarParecer => ImpedimentosDoParecer.Count == 0;

    public override string ToString() => nameof(ParticipacaoNaAvaliacao);
}
