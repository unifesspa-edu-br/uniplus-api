namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;

public sealed class DestinoDaVagaRemanejada : EntityBase
{
    public Guid LinhaDeRemanejamentoId { get; private set; }
    public int Ordem { get; private set; }
    public string ModalidadeCodigo { get; private set; } = string.Empty;

    private DestinoDaVagaRemanejada() { }

    internal DestinoDaVagaRemanejada(Guid linhaId, int ordem, string codigo)
    {
        LinhaDeRemanejamentoId = linhaId;
        Ordem = ordem;
        ModalidadeCodigo = codigo;
    }
}
