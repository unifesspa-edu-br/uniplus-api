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
    [CodigoDeContrato("EM_VERIFICACAO", "Em verificação")]
    EmVerificacao = 4,
    [CodigoDeContrato("RECUSADO", "Recusado")]
    Recusado = 5,
    [CodigoDeContrato("REENVIO_NECESSARIO", "Reenvio necessário")]
    ReenvioNecessario = 6,
}
