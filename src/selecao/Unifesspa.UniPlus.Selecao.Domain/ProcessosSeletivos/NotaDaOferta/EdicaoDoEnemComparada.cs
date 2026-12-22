namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

/// <summary>Uma edição do ENEM depois de aplicadas as regras de eliminação do processo.</summary>
/// <param name="ValorComparado">
/// O valor usado para comparar as edições entre si; a nota final se calcula à parte, pela média da edição usada. Existe também na edição
/// eliminada, que não concorre; é nulo apenas na edição sem resultado.
/// </param>
/// <param name="Eliminacoes">Todas as regras que atingem a edição, na ordem do processo.</param>
public sealed record EdicaoDoEnemComparada(
    EdicaoDoEnemNaOferta Edicao, decimal? ValorComparado, IReadOnlyList<EliminacaoAtingida> Eliminacoes)
{
    public bool Valida => Edicao.Media is not null && Eliminacoes.Count == 0;
}
