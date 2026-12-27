namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>
/// O que se informa para decidir o recurso. O sentido não se informa: é o apurado na votação ou, onde uma só pessoa decide, o do
/// motivo escolhido.
/// </summary>
/// <param name="PropostaId">A proposta sobre a qual se decide.</param>
/// <param name="MotivoId">O motivo no cadastro, entre os que o processo escolheu.</param>
/// <param name="Justificativa">O texto em claro.</param>
public sealed record PedidoDeDecisao(Guid PropostaId, Guid? MotivoId, string? Justificativa)
{
    // O motivo tem sentido e a justificativa é texto sensível: nenhum dos dois aparece.
    public override string ToString() => $"{nameof(PedidoDeDecisao)} {{ PropostaId = {PropostaId} }}";
}
