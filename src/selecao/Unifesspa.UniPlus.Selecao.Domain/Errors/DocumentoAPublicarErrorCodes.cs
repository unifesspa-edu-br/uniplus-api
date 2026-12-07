namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro do documento que o processo envia para publicar.</summary>
public static class DocumentoAPublicarErrorCodes
{
    public const string NaoEncontrado = "DocumentoAPublicar.NaoEncontrado";
    public const string Publicado = "DocumentoAPublicar.Publicado";
    public const string NaoConfirmado = "DocumentoAPublicar.NaoConfirmado";
    public const string StatusInvalidoParaConfirmacao = "DocumentoAPublicar.StatusInvalidoParaConfirmacao";
    public const string TipoDeMidiaNaoAceito = "DocumentoAPublicar.TipoDeMidiaNaoAceito";
    public const string NomeArquivoInvalido = "DocumentoAPublicar.NomeArquivoInvalido";
    public const string FinalidadeInvalida = "DocumentoAPublicar.FinalidadeInvalida";
    public const string FormatoNaoAceitoParaAFinalidade = "DocumentoAPublicar.FormatoNaoAceitoParaAFinalidade";
}
