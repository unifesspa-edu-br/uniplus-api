namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O que a verificação de segurança disse do arquivo reenviado no recurso.</summary>
public enum SituacaoDoArquivoNoReexame
{
    [CodigoDeContrato("VERIFICADO", "Verificado", Descricao = "O arquivo passou pela verificação e pode ser aberto.")]
    Verificado = 1,

    [CodigoDeContrato("EM_VERIFICACAO", "Em verificação", Descricao = "O arquivo ainda está na verificação.")]
    EmVerificacao = 2,

    [CodigoDeContrato("RECUSADO", "Recusado", Descricao = "O arquivo não passou pela verificação e não se abre.")]
    Recusado = 3,

    [CodigoDeContrato("NAO_RECEBIDO", "Não recebido", Descricao = "O envio não se completou, e o arquivo não se abre.")]
    NaoRecebido = 4,
}
