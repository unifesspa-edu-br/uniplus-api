namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A etapa em que está a criação ou o cancelamento de uma sala da sessão.</summary>
public enum SituacaoDaSala
{
    [CodigoDeContrato("POR_CRIAR", "Por criar")]
    PorCriar = 1,
    [CodigoDeContrato("AGUARDANDO_CONFERENCIA", "Aguardando conferência")]
    AguardandoConferencia = 2,
    [CodigoDeContrato("CONFIGURANDO", "Configurando")]
    Configurando = 3,
    [CodigoDeContrato("PRONTA", "Pronta")]
    Pronta = 4,
    [CodigoDeContrato("NAO_CRIADA", "Não criada")]
    NaoCriada = 5,
    [CodigoDeContrato("POR_CANCELAR", "Por cancelar")]
    PorCancelar = 6,
    [CodigoDeContrato("CANCELADA", "Cancelada")]
    Cancelada = 7,
    [CodigoDeContrato("LINK_INFORMADO", "Link informado")]
    LinkInformado = 8,
}
