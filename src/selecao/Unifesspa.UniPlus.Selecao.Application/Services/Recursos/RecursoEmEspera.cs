namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Um recurso que continua sem banca, com o motivo que vai ao registro técnico.</summary>
public sealed record RecursoEmEspera(Guid ProcessoSeletivoId, Guid JulgamentoId, string Motivo);
