namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Enums;

/// <summary>
/// O que cada finalidade aceita de formato: o edital é publicado como está, em PDF; o que o
/// acompanha pode ser PDF, DOCX ou ODT. A planilha ODS não se envia: só o sistema a gera.
/// </summary>
public static class FinalidadesDeDocumento
{
    /// <summary>A finalidade é de um documento que uma pessoa envia, e não de um que o sistema gera.</summary>
    public static bool EnviadaPorPessoa(FinalidadeDoDocumento finalidade) =>
        finalidade is FinalidadeDoDocumento.DocumentoDoEdital or FinalidadeDoDocumento.AnexoDoEdital or FinalidadeDoDocumento.DocumentoDeAto;

    /// <summary>O formato é aceito no envio para a finalidade.</summary>
    public static bool AceitaFormato(FinalidadeDoDocumento finalidade, FormatoDeDocumento formato) => finalidade switch
    {
        FinalidadeDoDocumento.DocumentoDoEdital => formato == FormatoDeDocumento.Pdf,
        FinalidadeDoDocumento.AnexoDoEdital or FinalidadeDoDocumento.DocumentoDeAto => formato != FormatoDeDocumento.Ods,
        _ => false,
    };
}
