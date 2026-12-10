namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

public static class MensagensDoDocumentoAPublicar
{
    public const string AnexoNomeRepetido = "Há mais de um anexo com o mesmo nome no ato. O nome do download leva a extensão do arquivo, então 'quadro' e 'quadro.pdf' são o mesmo nome.";
    public const string NaoEncontrado = "Documento não encontrado neste Processo Seletivo.";
    public const string Publicado = "O documento é citado por um ato do processo e não pode ser removido.";
    public const string NaoConfirmado = "O documento ainda está em verificação ou foi recusado. Aguarde a verificação ou envie outro arquivo.";
}
