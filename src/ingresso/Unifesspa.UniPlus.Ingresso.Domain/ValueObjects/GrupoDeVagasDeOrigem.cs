namespace Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

public sealed record GrupoDeVagasDeOrigem
{
    public CopiaDaOfertaDeCurso Oferta { get; private set; } = null!;
    public ModalidadeDaConvocacao Modalidade { get; private set; } = null!;

    private GrupoDeVagasDeOrigem() { }

    public GrupoDeVagasDeOrigem(CopiaDaOfertaDeCurso oferta, ModalidadeDaConvocacao modalidade)
    {
        ArgumentNullException.ThrowIfNull(oferta);
        ArgumentNullException.ThrowIfNull(modalidade);
        Oferta = oferta.ParaNovoDono();
        Modalidade = modalidade.ParaNovoDono();
    }

    internal GrupoDeVagasDeOrigem ParaNovoDono() => new(Oferta, Modalidade);
}
