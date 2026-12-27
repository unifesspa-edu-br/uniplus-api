namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Os formatos em que cada anexo do resultado sai. Acrescentar um exige aumentar <see cref="VersaoDoModeloDoDocumento"/>.</summary>
public static class FormatosDoDocumento
{
    public static IReadOnlyList<FormatoDeDocumento> Exigidos { get; } = [FormatoDeDocumento.Pdf];
}
