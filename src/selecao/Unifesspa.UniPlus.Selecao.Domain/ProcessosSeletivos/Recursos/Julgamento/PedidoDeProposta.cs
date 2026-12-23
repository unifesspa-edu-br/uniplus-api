namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>O que se informa para propor o resultado do recurso.</summary>
/// <param name="ItemMelhora">Se a proposta melhora o que a pessoa contestou.</param>
/// <param name="Notas">As notas do ENEM que a proposta corrige; vazia quando não corrige nota.</param>
public sealed record PedidoDeProposta(bool ItemMelhora, IReadOnlyList<NotaInformadaNaProposta> Notas)
{
    // Se a proposta melhora o que foi contestado revela o resultado, e as notas são dado pessoal: só a quantidade aparece.
    public override string ToString() => $"{nameof(PedidoDeProposta)} {{ Notas = {Notas.Count} }}";
}
