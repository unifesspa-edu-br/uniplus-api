namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Até onde o cálculo da classificação preencheu as vagas de uma oferta de curso.</summary>
public enum SituacaoDaOfertaNoCalculo
{
    /// <summary>Todas as vagas da oferta foram calculadas, tenham ou não candidato.</summary>
    [CodigoDeContrato("CONCLUIDA", "Concluída")]
    Concluida = 1,

    /// <summary>Pessoas empatadas, sem critério que as separe, disputam a última vaga desta oferta.</summary>
    [CodigoDeContrato("INTERROMPIDA_POR_EMPATE", "Interrompida por empate")]
    InterrompidaPorEmpate = 2,

    /// <summary>Não há disputa nesta oferta, mas parte das vagas dela depende do que for decidido em outra.</summary>
    [CodigoDeContrato("DEPENDE_DE_OUTRA_OFERTA", "Depende de outra oferta")]
    DependeDeOutraOferta = 3,
}
