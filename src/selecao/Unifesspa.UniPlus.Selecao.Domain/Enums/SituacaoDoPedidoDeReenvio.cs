namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que ponto está um item cujo reenvio se pediu à pessoa.</summary>
public enum SituacaoDoPedidoDeReenvio
{
    [CodigoDeContrato("ABERTO", "Aguardando o reenvio")]
    Aberto = 1,

    [CodigoDeContrato("ALTERADO_NO_FORMULARIO", "Alterado no formulário")]
    AlteradoNoFormulario = 2,

    [CodigoDeContrato("PRAZO_ENCERRADO", "Prazo encerrado")]
    PrazoEncerrado = 3,
}
