namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum OperacaoDoHistoricoDoDocumento
{
    [CodigoDeContrato("ENVIADO", "Enviado", Descricao = "Enviado")]
    Enviado = 1,
    [CodigoDeContrato("SUBSTITUIDO", "Substituido", Descricao = "Substituido")]
    Substituido,
    [CodigoDeContrato("REMOVIDO", "Removido", Descricao = "Removido")]
    Removido,
    [CodigoDeContrato("ARQUIVO_ELIMINADO", "ArquivoEliminado", Descricao = "ArquivoEliminado")]
    ArquivoEliminado,
}
