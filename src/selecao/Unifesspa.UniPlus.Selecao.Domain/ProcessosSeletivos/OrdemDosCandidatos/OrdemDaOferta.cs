namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

/// <summary>O resultado da ordenação das pessoas candidatas de uma oferta.</summary>
public abstract record OrdemDaOferta;

/// <summary>A ordem de todas as pessoas, da primeira à última.</summary>
public sealed record OrdemCalculada(IReadOnlyList<PosicaoNaOrdem> Posicoes) : OrdemDaOferta;

/// <summary>
/// Não há ordem: pessoas empatadas não têm o dado que o critério seguinte compara. Traz uma falta por pessoa, a primeira que a
/// impediu, por critério e depois por número de inscrição.
/// </summary>
public sealed record OrdemImpedida(IReadOnlyList<DadoAusenteNoDesempate> Faltas) : OrdemDaOferta;
