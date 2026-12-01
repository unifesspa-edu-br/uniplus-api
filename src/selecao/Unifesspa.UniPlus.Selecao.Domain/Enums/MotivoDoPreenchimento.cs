namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum MotivoDoPreenchimento
{
    [CodigoDeContrato("FORMULARIO", "Formulário")]
    Formulario = 1,

    [CodigoDeContrato("CORRECAO_PEDIDA", "Correção pedida")]
    CorrecaoPedida = 2,

    [CodigoDeContrato("CORRECAO_PELO_RECURSO", "Correção pelo recurso")]
    CorrecaoPeloRecurso = 3,

    [CodigoDeContrato("REENVIO_PEDIDO", "Reenvio pedido")]
    ReenvioPedido = 4,

    [CodigoDeContrato("IMPORTACAO", "Importação")]
    Importacao = 5,

}
