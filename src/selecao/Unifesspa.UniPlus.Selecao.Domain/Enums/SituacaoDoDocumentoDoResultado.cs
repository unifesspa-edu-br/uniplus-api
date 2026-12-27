namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que pé está um documento do resultado.</summary>
public enum SituacaoDoDocumentoDoResultado
{
    [CodigoDeContrato("EM_GERACAO", "Em geração")]
    EmGeracao = 1,

    /// <summary>Os arquivos foram gerados. Não diz que ainda correspondem aos dados de agora.</summary>
    [CodigoDeContrato("PRONTO", "Pronto")]
    Pronto = 2,

    [CodigoDeContrato("FALHOU", "Não foi possível gerar")]
    Falhou = 3,

    [CodigoDeContrato("DESCARTADO", "Os dados mudaram durante a geração", Descricao = "Esta situação não volta a mudar.")]
    Descartado = 4,

    [CodigoDeContrato("SUBSTITUIDO", "Substituído por emissão mais recente", Descricao = "Esta situação não volta a mudar.")]
    Substituido = 5,
}
