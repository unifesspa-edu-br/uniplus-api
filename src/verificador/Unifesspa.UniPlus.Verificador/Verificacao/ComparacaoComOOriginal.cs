namespace Unifesspa.UniPlus.Verificador.Verificacao;

using System.Security.Cryptography;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>Confere que o arquivo enviado começa com o original do pedido, intacto, e tem um acréscimo depois dele.</summary>
public static class ComparacaoComOOriginal
{
    private const int BytesPorBloco = 81920;

    /// <exception cref="InvalidOperationException">O original do pedido não tem tamanho positivo ou SHA-256 válido.</exception>
    public static void ConferirPedido(PedidoDeVerificacaoDeArquivo pedido)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        if (pedido.InicioEsperado is not { } original)
        {
            return;
        }

        try
        {
            DadosDoArquivoVerificado.ConferirTamanhoEHash(original.TamanhoBytes, long.MaxValue, original.HashSha256);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException($"O pedido do arquivo {pedido.ArquivoId} traz um início esperado malformado.", ex);
        }
    }

    /// <returns>Por que recusar; nulo quando o arquivo passa ou o pedido não pede comparação.</returns>
    public static async Task<MotivoDaRecusa?> MotivoDeRecusaAsync(Stream arquivo, InicioEsperado? original, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        if (original is null)
        {
            return null;
        }

        if (!await ComecaComAsync(arquivo, original, cancellationToken).ConfigureAwait(false))
        {
            return MotivoDaRecusa.OriginalNaoCorresponde;
        }

        return arquivo.Length > original.TamanhoBytes ? null : MotivoDaRecusa.OriginalSemAcrescimo;
    }

    private static async Task<bool> ComecaComAsync(Stream arquivo, InicioEsperado original, CancellationToken cancellationToken) =>
        arquivo.Length >= original.TamanhoBytes
        && string.Equals(
            await ResumoDoInicioAsync(arquivo, original.TamanhoBytes, cancellationToken).ConfigureAwait(false),
            original.HashSha256,
            StringComparison.Ordinal);

    // Lê em blocos só os primeiros bytes, sem carregar o arquivo na memória.
    private static async Task<string> ResumoDoInicioAsync(Stream arquivo, long tamanho, CancellationToken cancellationToken)
    {
        using IncrementalHash resumo = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] bloco = new byte[BytesPorBloco];
        arquivo.Position = 0;

        long restantes = tamanho;
        while (restantes > 0)
        {
            int parte = (int)Math.Min(restantes, bloco.Length);
            await arquivo.ReadExactlyAsync(bloco.AsMemory(0, parte), cancellationToken).ConfigureAwait(false);
            resumo.AppendData(bloco, 0, parte);
            restantes -= parte;
        }

        return Convert.ToHexStringLower(resumo.GetHashAndReset());
    }
}
