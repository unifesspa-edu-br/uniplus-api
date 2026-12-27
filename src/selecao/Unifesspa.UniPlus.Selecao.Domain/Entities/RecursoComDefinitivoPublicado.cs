namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Regras.Enums;

public sealed record RecursoComDefinitivoPublicado(
    Guid RecursoId, Guid InscricaoId, Guid JulgamentoId, TipoMotivoDeDecisao TipoDeDecisao, bool Deferido);
