namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>Uma decisão que o resultado publicado traz para a pessoa.</summary>
/// <param name="Decisao">A decisão, na forma em que ela pode ser contestada.</param>
/// <param name="Desfavoravel">Se a decisão foi desfavorável à pessoa; nulo quando o sistema ainda não consegue dizer.</param>
public sealed record DecisaoDaPessoa(DecisaoContestada Decisao, bool? Desfavoravel);
