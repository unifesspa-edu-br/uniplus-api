namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

/// <summary>O que a conclusão do reexame gravou.</summary>
/// <param name="RecursoId">O recurso reexaminado.</param>
/// <param name="ConcluidoEm">O instante do registro.</param>
/// <param name="AguardandoVerificacao">Quantos documentos ainda esperam a verificação de segurança e não foram concluídos.</param>
public sealed record ReexameConcluidoDto(Guid RecursoId, DateTimeOffset ConcluidoEm, int AguardandoVerificacao);
