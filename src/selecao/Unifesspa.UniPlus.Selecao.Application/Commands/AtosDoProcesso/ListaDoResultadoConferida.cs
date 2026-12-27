namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O que a publicação concluiu sobre o documento do resultado informado no pedido.</summary>
/// <param name="Recusas">O que impede publicar.</param>
/// <param name="Anexos">Os PDFs assinados e as planilhas do documento aceito, na ordem de publicação.</param>
/// <param name="Assinante">Os nomes gravados no documento aceito; nulo quando o ato leva o assinante do pedido.</param>
internal sealed record ListaDoResultadoConferida(
    IReadOnlyList<FieldError> Recusas, IReadOnlyList<AnexoConferido> Anexos, string? Assinante = null)
{
    /// <summary>Os nomes de todos os arquivos gerados do documento: cada um vira um anexo do ato.</summary>
    public IReadOnlyList<string> NomesGerados { get; init; } = [];

    public static ListaDoResultadoConferida Nenhuma { get; } = new([], []);

    public static ListaDoResultadoConferida Recusada(params IReadOnlyList<FieldError> causas) => new(causas, []);

    /// <summary>
    /// O ato com os PDFs assinados e as planilhas depois dos anexos enviados; o campo <c>assinante</c> recebe os nomes gravados no documento.
    /// Sem documento aceito, o mesmo ato.
    /// </summary>
    public AtoAPublicar Em(AtoAPublicar ato)
    {
        ArgumentNullException.ThrowIfNull(ato);
        return Assinante is { } nomes
            ? ato with { Assinante = nomes, Documentos = ato.Documentos with { Anexos = [.. ato.Documentos.Anexos, .. Anexos] } }
            : ato;
    }
}
