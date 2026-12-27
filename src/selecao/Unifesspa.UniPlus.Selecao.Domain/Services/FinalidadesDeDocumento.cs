namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Enums;

/// <summary>
/// O que cada finalidade aceita de formato: o edital é publicado como está, em PDF; o que o
/// acompanha pode ser PDF, DOCX ou ODT. A planilha ODS não se envia: só o sistema a gera.
/// </summary>
public static class FinalidadesDeDocumento
{
    /// <summary>
    /// As finalidades que as rotas de documentos a publicar enviam, listam e abrem. O arquivo que o sistema gera fica de fora, e a
    /// lista assinada também, porque só se envia e se abre pela rota do documento do resultado.
    /// </summary>
    public static IReadOnlyList<FinalidadeDoDocumento> DasRotasDeDocumentosAPublicar { get; } =
        [FinalidadeDoDocumento.DocumentoDoEdital, FinalidadeDoDocumento.AnexoDoEdital, FinalidadeDoDocumento.DocumentoDeAto];

    /// <summary>A finalidade é aceita nas rotas de documentos a publicar.</summary>
    public static bool AceitaNasRotasDeDocumentosAPublicar(FinalidadeDoDocumento finalidade) =>
        DasRotasDeDocumentosAPublicar.Contains(finalidade);

    /// <summary>O formato é aceito no envio para a finalidade.</summary>
    public static bool AceitaFormato(FinalidadeDoDocumento finalidade, FormatoDeDocumento formato) => finalidade switch
    {
        FinalidadeDoDocumento.DocumentoDoEdital => formato == FormatoDeDocumento.Pdf,
        FinalidadeDoDocumento.AnexoDoEdital or FinalidadeDoDocumento.DocumentoDeAto => formato != FormatoDeDocumento.Ods,
        _ => false,
    };
}
