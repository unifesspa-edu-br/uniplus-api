namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Em que ponto está um item cujo reenvio se pediu, pelo que a pessoa enviou depois.</summary>
public static class SituacaoDoItemPedido
{
    /// <param name="resumoDoConferido">O resumo do que a banca conferiu ao pedir o reenvio.</param>
    /// <param name="resumoDoEnviadoDepois">O resumo do que há no item; nulo quando o formulário não foi enviado depois da conclusão.</param>
    /// <param name="prazoEncerrado">O prazo do formulário já terminou.</param>
    public static SituacaoDoPedidoDeReenvio De(
        ReadOnlySpan<byte> resumoDoConferido, byte[]? resumoDoEnviadoDepois, bool prazoEncerrado)
    {
        // Reenviar o mesmo conteúdo não atende ao pedido.
        if (resumoDoEnviadoDepois is not null && !resumoDoConferido.SequenceEqual(resumoDoEnviadoDepois))
        {
            return SituacaoDoPedidoDeReenvio.AlteradoNoFormulario;
        }

        return prazoEncerrado ? SituacaoDoPedidoDeReenvio.PrazoEncerrado : SituacaoDoPedidoDeReenvio.Aberto;
    }
}
