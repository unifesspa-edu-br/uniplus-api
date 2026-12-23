namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// A resposta de quem avalia a um item da lista de conferência da banca. Orienta a análise e não muda o resultado do parecer
/// (UNI-REQ-0653).
/// </summary>
public enum RespostaDaConferencia
{
    [CodigoDeContrato("ATENDIDO", "Atendido")]
    Atendido = 1,
    [CodigoDeContrato("NAO_ATENDIDO", "Não atendido")]
    NaoAtendido = 2,
    [CodigoDeContrato("NAO_SE_APLICA", "Não se aplica")]
    NaoSeAplica = 3,
}
