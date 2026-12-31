namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A etapa em que está a criação ou o cancelamento de uma sala da sessão.</summary>
public enum SituacaoDaSala
{
    [CodigoDeContrato("POR_CRIAR", "Sala por criar")]
    PorCriar = 1,
    [CodigoDeContrato("AGUARDANDO_CONFERENCIA", "Aguardando o link da sala")]
    AguardandoConferencia = 2,
    [CodigoDeContrato("CONFIGURANDO", "Sala em configuração")]
    Configurando = 3,
    [CodigoDeContrato("PRONTA", "Sala pronta")]
    Pronta = 4,
    [CodigoDeContrato("NAO_CRIADA", "Sala não criada")]
    NaoCriada = 5,
    [CodigoDeContrato("POR_CANCELAR", "Sala por cancelar")]
    PorCancelar = 6,
    [CodigoDeContrato("CANCELADA", "Sala cancelada")]
    Cancelada = 7,
    [CodigoDeContrato("LINK_INFORMADO", "Link informado à mão")]
    LinkInformado = 8,
}
