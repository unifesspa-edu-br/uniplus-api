namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Um recurso com decisão contestada ainda fora de qualquer julgamento.</summary>
/// <param name="ProcessoSeletivoId">O processo seletivo do recurso.</param>
/// <param name="RecursoId">O recurso.</param>
/// <param name="RecebidoEm">Quando entrou no recurso a decisão pendente mais antiga.</param>
public sealed record RecursoSemJulgamento(Guid ProcessoSeletivoId, Guid RecursoId, DateTimeOffset RecebidoEm);
