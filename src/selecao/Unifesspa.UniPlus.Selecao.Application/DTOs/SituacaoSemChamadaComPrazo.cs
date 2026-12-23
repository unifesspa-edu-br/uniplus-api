namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Por que o processo não tem nenhuma chamada com prazo para a manifestação de interesse (UNI-REQ-0503).</summary>
public enum SituacaoSemChamadaComPrazo
{
    [CodigoDeContrato("NAO_PREVISTA", "Não prevista", Descricao = "O processo seletivo não prevê manifestação de interesse. O candidato não precisa confirmar nada.")]
    NaoPrevista = 1,
    [CodigoDeContrato("SEM_PRAZO_DEFINIDO", "Sem prazo definido", Descricao = "O processo seletivo prevê a manifestação de interesse, mas o prazo ainda não foi definido em nenhuma chamada.")]
    SemPrazoDefinido,
}
