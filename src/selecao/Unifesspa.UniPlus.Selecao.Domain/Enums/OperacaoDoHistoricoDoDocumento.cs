namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum OperacaoDoHistoricoDoDocumento
{
    [CodigoDeContrato("ENVIADO", "Enviado")]
    Enviado = 1,
    [CodigoDeContrato("SUBSTITUIDO", "Substituído")]
    Substituido,
    [CodigoDeContrato("REMOVIDO", "Removido")]
    Removido,
    [CodigoDeContrato("ARQUIVO_ELIMINADO", "Arquivo eliminado")]
    ArquivoEliminado,
}
