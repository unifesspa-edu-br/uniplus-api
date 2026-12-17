namespace Unifesspa.UniPlus.Infrastructure.Core.CorpoDaRequisicao;

using Microsoft.AspNetCore.Http;

/// <summary>
/// Lê o corpo da requisição em memória, só quando chamada e sem passar do limite: nunca guarda mais do que o limite e um
/// byte, o que basta para saber que o corpo o excede.
/// </summary>
/// <remarks>
/// O corpo que passa do limite falha com a mesma exceção que o servidor lança quando o limite da operação é ultrapassado,
/// e o <c>GlobalExceptionMiddleware</c> a traduz na mesma resposta 413. O corpo não é decodificado nem interpretado aqui.
/// </remarks>
public static class LeituraLimitadaDoCorpo
{
    private const string MensagemDoCorpoAcimaDoLimite = "O corpo da requisição passa do limite de tamanho aceito.";

    /// <summary>Os bytes do corpo da requisição, como chegaram; vazio quando a requisição não traz corpo.</summary>
    /// <param name="requisicao">A requisição cujo corpo se lê.</param>
    /// <param name="limiteEmBytes">O tamanho máximo aceito para o corpo; maior que zero.</param>
    /// <param name="cancellationToken">O cancelamento da requisição.</param>
    /// <exception cref="BadHttpRequestException">O corpo passa do limite; o status é 413.</exception>
    public static async Task<ReadOnlyMemory<byte>> LerAsync(HttpRequest requisicao, int limiteEmBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requisicao);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limiteEmBytes);

        byte[] lido = new byte[limiteEmBytes + 1];
        int total = await EncherAsync(requisicao.Body, lido, cancellationToken).ConfigureAwait(false);

        return total > limiteEmBytes
            ? throw new BadHttpRequestException(MensagemDoCorpoAcimaDoLimite, StatusCodes.Status413PayloadTooLarge)
            : lido.AsMemory(0, total);
    }

    // Lê até encher o destino ou acabar o corpo; o destino tem um byte além do limite, e é ele que revela o excesso.
    private static async Task<int> EncherAsync(Stream corpo, byte[] destino, CancellationToken cancellationToken)
    {
        int total = 0;
        while (total < destino.Length)
        {
            int parcela = await corpo.ReadAsync(destino.AsMemory(total), cancellationToken).ConfigureAwait(false);
            if (parcela == 0)
            {
                break;
            }

            total += parcela;
        }

        return total;
    }
}
