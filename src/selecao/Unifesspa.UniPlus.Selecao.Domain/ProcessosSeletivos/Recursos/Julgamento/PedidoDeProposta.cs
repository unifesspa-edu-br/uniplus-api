namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public sealed record PedidoDeProposta(IReadOnlyList<NotaInformadaNaProposta> Notas)
{
    public override string ToString() => nameof(PedidoDeProposta);
}
