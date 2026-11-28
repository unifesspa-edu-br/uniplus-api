namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

/// <summary>
/// O que uma consulta calculada sobre o rascunho responde: o corpo da resposta e a revisão do rascunho em que foi calculado, que a
/// rota entrega no cabeçalho <c>X-Revisao-Do-Rascunho</c>.
/// </summary>
/// <param name="Corpo">O que a consulta calculou.</param>
/// <param name="Revisao">A revisão do rascunho lido, a mesma que a exportação do documento informa no <c>ETag</c>.</param>
public sealed record RespostaComRevisaoDoRascunho<T>(T Corpo, string Revisao);
