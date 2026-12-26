namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Os formatos em que cada anexo do resultado sai: o PDF, que recebe assinatura, e a planilha ODS. Acrescentar um exige aumentar
/// <see cref="VersaoDoModeloDoDocumento"/>.
/// </summary>
public static class FormatosDoDocumento
{
    public static IReadOnlyList<FormatoDeDocumento> Exigidos { get; } = [FormatoDeDocumento.Pdf, FormatoDeDocumento.Ods];
}
