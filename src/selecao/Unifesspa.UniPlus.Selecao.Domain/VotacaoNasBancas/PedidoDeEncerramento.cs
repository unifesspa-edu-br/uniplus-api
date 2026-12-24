namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Um pedido de encerramento da votação, com o que já se conferiu dele fora da coleção dos votos.</summary>
/// <param name="NumeroDaVotacao">A votação que a pessoa quer encerrar.</param>
/// <param name="RecusasDaSituacao">As recusas pela situação do cadastro.</param>
public sealed record PedidoDeEncerramento(int NumeroDaVotacao, IReadOnlyList<FieldError> RecusasDaSituacao)
{
    public override string ToString() => nameof(PedidoDeEncerramento);
}
