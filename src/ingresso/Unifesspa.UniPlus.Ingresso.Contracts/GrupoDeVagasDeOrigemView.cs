namespace Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Oferta de curso e modalidade pelas quais a pessoa foi convocada.</summary>
public sealed record GrupoDeVagasDeOrigemView(Guid OfertaCursoId, string ModalidadeCodigo, string ModalidadeNome);
