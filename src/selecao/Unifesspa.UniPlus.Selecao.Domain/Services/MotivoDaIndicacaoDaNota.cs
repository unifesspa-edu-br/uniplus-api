namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum MotivoDaIndicacaoDaNota
{
    [CodigoDeContrato("SO_UMA_NOTA", "Só uma nota")]
    SoUmaNota = 1,
    [CodigoDeContrato("MAIOR_NOTA", "Maior nota")]
    MaiorNota = 2,
    [CodigoDeContrato("DESEMPATE_POR_AREA", "Desempate por área")]
    DesempatePorArea = 3,
    [CodigoDeContrato("EMPATE", "Empate")]
    Empate = 4,
    [CodigoDeContrato("NENHUMA_LINHA_CONCORRE", "Nenhuma linha concorre neste curso")]
    NenhumaLinhaConcorre = 5,
}
