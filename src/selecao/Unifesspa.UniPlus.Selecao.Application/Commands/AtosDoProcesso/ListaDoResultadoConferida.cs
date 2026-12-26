namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O que a publicação concluiu sobre o documento do resultado informado no pedido.</summary>
/// <param name="Recusas">O que impede publicar.</param>
/// <param name="Planilhas">As planilhas do documento aceito, na ordem dos anexos do resultado.</param>
/// <param name="Assinante">Os nomes gravados no documento aceito; nulo quando o ato leva o assinante do pedido.</param>
internal sealed record ListaDoResultadoConferida(
    IReadOnlyList<FieldError> Recusas, IReadOnlyList<AnexoConferido> Planilhas, string? Assinante = null)
{
    public static ListaDoResultadoConferida Nenhuma { get; } = new([], []);

    public static ListaDoResultadoConferida Recusada(params IReadOnlyList<FieldError> causas) => new(causas, []);

    /// <summary>
    /// O ato com as planilhas depois dos anexos enviados; o campo <c>assinante</c> do ato recebe os nomes gravados no documento do resultado.
    /// Sem documento aceito, o mesmo ato.
    /// </summary>
    public AtoAPublicar Em(AtoAPublicar ato)
    {
        ArgumentNullException.ThrowIfNull(ato);
        return Assinante is { } nomes
            ? ato with { Assinante = nomes, Documentos = ato.Documentos with { Anexos = [.. ato.Documentos.Anexos, .. Planilhas] } }
            : ato;
    }
}
