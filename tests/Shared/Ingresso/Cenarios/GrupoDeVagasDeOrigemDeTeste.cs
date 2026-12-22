namespace Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;

using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

public sealed class GrupoDeVagasDeOrigemDeTeste
{
    public Guid OfertaCursoOrigemId { get; init; } = Guid.NewGuid();

    public CopiaDaOfertaDeCurso Oferta { get; init; } = new CopiaDaOfertaDeCursoDeTeste().Construir();

    public string ModalidadeCodigo { get; init; } = "GERAL";

    public GrupoDeVagasDeOrigem Construir() =>
        new(OfertaCursoOrigemId, Oferta, new ModalidadeDaConvocacao(ModalidadeCodigo, "Modalidade de concorrência"));
}
