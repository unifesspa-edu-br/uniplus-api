namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum CausaDaDecisaoPorAplicar
{
    [CodigoDeContrato("CONFLITO_DO_INEP", "Há conflito no retorno do INEP. Resolva o conflito e reenvie.")]
    ConflitoDoInep = 1,
    [CodigoDeContrato("APLICACAO_NAO_CONFIRMADA", "A aplicação automática não foi confirmada. Reenvie.")]
    AplicacaoNaoConfirmada = 2,
    [CodigoDeContrato("CONFIGURACAO_INDISPONIVEL", "A configuração do processo na data da decisão precisa de verificação técnica. Procure o suporte.")]
    ConfiguracaoIndisponivel = 3,
    [CodigoDeContrato("FALHA_TECNICA", "A aplicação precisa de verificação técnica. Procure o suporte.")]
    FalhaTecnica = 4,
}
