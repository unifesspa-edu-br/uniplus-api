namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Se o documento que a banca analisa foi entregue. Fala da entrega, e não do julgamento.</summary>
public enum SituacaoDaEntrega
{
    [CodigoDeContrato("ENTREGUE", "Entregue", Descricao = "O documento foi entregue, e quem consulta pode abrir os arquivos.")]
    Entregue = 1,

    [CodigoDeContrato("NAO_ENTREGUE", "Não entregue", Descricao = "Não há arquivo entregue para o documento.")]
    NaoEntregue = 2,

    [CodigoDeContrato("ENTREGUE_SEM_ACESSO", "Entregue, sem acesso", Descricao = "O documento foi entregue, e quem consulta não pode abri-lo.")]
    EntregueSemAcesso = 3,
}
