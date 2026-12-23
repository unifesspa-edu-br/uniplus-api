namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma inscrição numa das ofertas de curso que ela escolheu.</summary>
public sealed record PessoaNoCurso(Guid InscricaoId, Guid OfertaCursoOrigemId);
