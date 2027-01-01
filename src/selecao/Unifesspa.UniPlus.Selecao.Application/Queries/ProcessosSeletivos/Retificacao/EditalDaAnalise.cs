namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;

using Domain.AnexosDoEdital;

/// <summary>Os anexos do edital informados na análise da retificação; a lista nula mantém a versão em vigor.</summary>
public sealed record EditalDaAnalise(IReadOnlyList<AnexoSolicitadoDoEdital>? Anexos);
