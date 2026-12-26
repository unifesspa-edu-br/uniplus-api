namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A situação do endereço gravado no formulário.</summary>
public enum SituacaoDaConfirmacaoDoEmail
{
    [CodigoDeContrato("NAO_INFORMADO", "Não informado")]
    NaoInformado = 1,

    [CodigoDeContrato("AGUARDANDO_CONFIRMACAO", "Aguardando confirmação")]
    AguardandoConfirmacao = 2,

    [CodigoDeContrato("CONFIRMADO", "Confirmado")]
    Confirmado = 3,
}
