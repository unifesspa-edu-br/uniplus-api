namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

using ValueObjects;

/// <summary>
/// A posição é o índice da regra na lista do processo, em base zero. Os parâmetros são os da regra nessa posição: a mesma regra pode
/// aparecer mais de uma vez no processo com parâmetros diferentes.
/// </summary>
public sealed record EliminacaoAtingida(int Posicao, ReferenciaRegra Regra, ParametrosRegraEliminacao Parametros);
