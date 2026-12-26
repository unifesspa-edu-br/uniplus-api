namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Se o ambiente envia o código de confirmação do endereço e se o envio do formulário o exige.</summary>
public enum PedidoDeConfirmacaoDoEmail
{
    [CodigoDeContrato("INDISPONIVEL", "Confirmação indisponível")]
    Indisponivel = 1,

    [CodigoDeContrato("OPCIONAL", "Confirmação opcional")]
    Opcional = 2,

    [CodigoDeContrato("OBRIGATORIO", "Confirmação obrigatória")]
    Obrigatorio = 3,
}
