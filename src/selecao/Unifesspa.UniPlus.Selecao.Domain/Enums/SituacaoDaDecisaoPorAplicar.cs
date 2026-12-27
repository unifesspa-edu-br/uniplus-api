namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SituacaoDaDecisaoPorAplicar
{
    [CodigoDeContrato("AGUARDA_APLICACAO_AUTOMATICA", "Aguarda a aplicação automática")]
    AguardaAplicacaoAutomatica = 1,
    [CodigoDeContrato("PRECISA_DE_ACAO", "Precisa de ação")]
    PrecisaDeAcao = 2,
}
