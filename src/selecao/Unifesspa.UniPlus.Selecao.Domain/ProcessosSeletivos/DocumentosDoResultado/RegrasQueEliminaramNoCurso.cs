namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>As regras do edital que eliminaram num curso quem continua concorrendo em outro.</summary>
/// <param name="Regras">Sem repetição e por posição.</param>
public sealed record RegrasQueEliminaramNoCurso(IReadOnlyList<RegraDeEliminacaoNoCurso> Regras) : ExplicacaoDaEliminacao;
