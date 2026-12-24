namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Um pedido de voto, com o que já se conferiu dele fora da coleção dos votos.</summary>
/// <param name="NumeroDaVotacao">A votação em que a pessoa quer votar.</param>
/// <param name="RecusasDoConteudo">As recusas do sentido, da observação e das marcações.</param>
/// <param name="RecusasDaSituacao">As recusas pela situação do cadastro.</param>
/// <param name="Voto">O voto cifrado; nulo quando há recusa que impediu prepará-lo.</param>
public sealed record PedidoDeVoto(
    int NumeroDaVotacao,
    IReadOnlyList<FieldError> RecusasDoConteudo,
    IReadOnlyList<FieldError> RecusasDaSituacao,
    VotoPreparado? Voto)
{
    public override string ToString() => nameof(PedidoDeVoto);
}
