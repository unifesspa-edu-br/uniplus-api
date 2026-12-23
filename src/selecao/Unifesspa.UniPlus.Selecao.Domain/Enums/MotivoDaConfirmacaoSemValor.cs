namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Por que uma confirmação de que a importação das notas terminou deixou de valer.</summary>
public enum MotivoDaConfirmacaoSemValor
{
    [CodigoDeContrato("ARQUIVO_RECEBIDO_DEPOIS", "Chegou arquivo do INEP depois da confirmação")]
    ArquivoRecebidoDepois,

    [CodigoDeContrato("CONFLITO_DECIDIDO_DEPOIS", "Um conflito do INEP foi decidido depois da confirmação")]
    ConflitoDecididoDepois,

    [CodigoDeContrato("ENVIO_GERADO_DEPOIS", "Um novo envio ao INEP foi gerado depois da confirmação")]
    EnvioGeradoDepois,

    [CodigoDeContrato("INSCRICOES_REABERTAS", "As inscrições foram reabertas depois da confirmação")]
    InscricoesReabertas,
}
