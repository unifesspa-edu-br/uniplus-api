namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

using ValueObjects;

/// <summary>
/// A posição é o índice da regra na lista do processo, em base zero.
/// </summary>
public sealed record EliminacaoAtingida(int Posicao, ReferenciaRegra Regra);
