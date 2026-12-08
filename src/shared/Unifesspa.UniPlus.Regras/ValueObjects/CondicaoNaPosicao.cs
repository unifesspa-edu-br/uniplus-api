namespace Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Uma condição e sua posição na entrada.</summary>
public sealed record CondicaoNaPosicao(int Clausula, int Posicao, CondicaoDnf Condicao);
