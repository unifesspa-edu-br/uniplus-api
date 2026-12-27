namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que pé está o reexame de um documento reenviado no recurso.</summary>
public enum SituacaoDoDocumentoNoReexame
{
    [CodigoDeContrato("PENDENTE", "Pendente", Descricao = "O documento espera a conclusão da banca.")]
    Pendente = 1,

    [CodigoDeContrato("AGUARDANDO_VERIFICACAO", "Aguardando verificação", Descricao = "Há arquivo do documento na verificação de segurança.")]
    AguardandoVerificacao = 2,

    [CodigoDeContrato("CONCLUIDO", "Concluído", Descricao = "A banca concluiu o documento.")]
    Concluido = 3,

    [CodigoDeContrato("NAO_REEXAMINADO", "Não reexaminado", Descricao = "Nenhum arquivo do documento pôde ser aberto.")]
    NaoReexaminado = 4,
}
