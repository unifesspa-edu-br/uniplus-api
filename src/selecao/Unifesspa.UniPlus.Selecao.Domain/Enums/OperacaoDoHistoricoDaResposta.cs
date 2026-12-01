namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum OperacaoDoHistoricoDaResposta
{
    [CodigoDeContrato("GRAVADO", "Gravado", Descricao = "Gravado")]
    Gravado = 1,
    [CodigoDeContrato("REMOVIDO", "Removido", Descricao = "Removido")]
    Removido,
}
