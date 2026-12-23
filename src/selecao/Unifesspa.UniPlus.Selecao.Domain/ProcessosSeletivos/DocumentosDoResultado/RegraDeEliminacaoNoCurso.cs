namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Uma regra de eliminação que o cálculo aplicou.</summary>
/// <param name="Posicao">O índice da regra na lista do processo, a partir de zero.</param>
public sealed record RegraDeEliminacaoNoCurso(int Posicao, string Codigo, string Versao);
