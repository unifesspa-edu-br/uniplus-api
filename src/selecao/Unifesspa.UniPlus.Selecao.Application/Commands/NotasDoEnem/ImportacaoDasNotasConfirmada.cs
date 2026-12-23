namespace Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

/// <summary>
/// A presidência confirmou o fim da importação das notas, o que inicia o cálculo da classificação. Leva só os identificadores, sem
/// dado pessoal.
/// </summary>
public sealed record ImportacaoDasNotasConfirmada(Guid ProcessoSeletivoId, Guid ConfirmacaoId);
