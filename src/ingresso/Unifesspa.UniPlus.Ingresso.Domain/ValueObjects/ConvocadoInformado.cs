namespace Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;

/// <summary>Uma linha da lista de convocados, como quem publica a informou.</summary>
/// <param name="NumeroInscricao">Número da inscrição.</param>
/// <param name="OfertaCursoId">Oferta de curso em que a pessoa é convocada.</param>
/// <param name="ModalidadeCodigo">Código da modalidade do grupo de vagas.</param>
/// <param name="Posicao">Posição da pessoa na lista.</param>
public sealed record ConvocadoInformado(string? NumeroInscricao, Guid OfertaCursoId, string? ModalidadeCodigo, int Posicao);
