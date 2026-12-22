namespace Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

public sealed record GrupoDeVagasDeOrigem
{
    /// <summary>Identificador da oferta de curso no cadastro; a cópia não o guarda.</summary>
    public Guid OfertaCursoOrigemId { get; private set; }

    public CopiaDaOfertaDeCurso Oferta { get; private set; } = null!;
    public ModalidadeDaConvocacao Modalidade { get; private set; } = null!;

    private GrupoDeVagasDeOrigem() { }

    public GrupoDeVagasDeOrigem(Guid ofertaCursoOrigemId, CopiaDaOfertaDeCurso oferta, ModalidadeDaConvocacao modalidade)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(ofertaCursoOrigemId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(oferta);
        ArgumentNullException.ThrowIfNull(modalidade);
        OfertaCursoOrigemId = ofertaCursoOrigemId;
        Oferta = oferta.ParaNovoDono();
        Modalidade = modalidade.ParaNovoDono();
    }

    internal GrupoDeVagasDeOrigem ParaNovoDono() => new(OfertaCursoOrigemId, Oferta, Modalidade);
}
