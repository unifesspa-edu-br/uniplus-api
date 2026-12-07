namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

public static class MensagensDoDocumentoAPublicar
{
    public const string NaoEncontrado = "Documento não encontrado neste Processo Seletivo.";
    public const string Publicado = "O documento é citado por um ato do processo e não pode ser removido.";
    public const string NaoConfirmado = "O documento ainda está em verificação ou foi recusado. Aguarde a verificação ou envie outro arquivo.";
}
