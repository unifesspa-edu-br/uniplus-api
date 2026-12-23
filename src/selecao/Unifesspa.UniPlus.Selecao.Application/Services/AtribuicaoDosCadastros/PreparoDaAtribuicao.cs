namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O pedido conferido, a justificativa já cifrada, ausente quando o pedido tem recusa, e a atribuição que cada cadastro tinha antes dos
/// bloqueios.
/// </summary>
internal sealed record AtribuicaoPreparada(PedidoDeAtribuicao Pedido, TextoSensivelCifrado? Justificativa,
    IReadOnlyDictionary<Guid, Guid?> AtribuicoesAntesDaEspera);

/// <summary>
/// O que se faz antes dos bloqueios: a cifra, que depende de outro serviço e não deve prender as linhas, e a leitura das atribuições, que
/// permite saber depois se alguma mudou enquanto se esperava.
/// </summary>
public sealed class PreparoDaAtribuicao(ICifradorDeTextoSensivel cifrador, IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    internal async Task<AtribuicaoPreparada> PrepararAsync(AtribuirCadastrosCommand command, CancellationToken cancellationToken)
    {
        PedidoDeAtribuicao pedido = PedidoDeAtribuicao.De(command);
        TextoSensivelCifrado? justificativa = pedido is { Recusas.Count: 0, Justificativa: { } texto }
            ? await cifrador.CifrarAsync(texto, cancellationToken).ConfigureAwait(false) : null;
        IReadOnlyDictionary<Guid, Guid?> atribuicoes = await avaliacoes.ObterAtribuicoesVigentesAsync(
            pedido.AvaliacaoIds, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        return new(pedido, justificativa, atribuicoes);
    }
}
