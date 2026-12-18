namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum CausaDaRecusaDaApuracao
{
    [CodigoDeContrato("EVIDENCIA_DA_INSCRICAO_NAO_LIDA", "A evidência do retorno do INEP não foi lida para a inscrição")]
    EvidenciaDaInscricaoNaoLida,
    [CodigoDeContrato("EVIDENCIA_DA_EDICAO_NAO_LIDA", "A evidência de uma edição exigida pela regra não foi lida")]
    EvidenciaDaEdicaoNaoLida,
    [CodigoDeContrato("ENQUADRAMENTO_INDISPONIVEL", "O enquadramento da inscrição não pôde ser calculado")]
    EnquadramentoIndisponivel,
}
