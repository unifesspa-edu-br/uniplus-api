namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>O que se informa para propor o resultado do recurso.</summary>
/// <param name="ItemMelhora">Se a proposta melhora o que a pessoa contestou.</param>
public sealed record PedidoDeProposta(bool ItemMelhora)
{
    // Se a proposta melhora o que foi contestado revela o resultado do recurso, e não aparece.
    public override string ToString() => nameof(PedidoDeProposta);
}
