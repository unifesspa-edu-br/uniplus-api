namespace Unifesspa.UniPlus.Configuracao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SituacaoDoArquivoDoModelo
{
    [CodigoDeContrato("PENDENTE", "Pendente")]
    Pendente = 1,
    [CodigoDeContrato("CONFIRMADO", "Confirmado")]
    Confirmado = 2,
    [CodigoDeContrato("RETIRADO", "Retirado")]
    Retirado = 3,
}
