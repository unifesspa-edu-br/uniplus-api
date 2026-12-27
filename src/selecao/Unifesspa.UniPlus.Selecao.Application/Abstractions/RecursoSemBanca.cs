namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Identifica um julgamento de recurso que ainda não tem banca.</summary>
public sealed record RecursoSemBanca(Guid ProcessoSeletivoId, Guid JulgamentoId);
