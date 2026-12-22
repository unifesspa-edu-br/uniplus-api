namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Como terminou um cálculo da classificação registrado.</summary>
public enum SituacaoDoCalculo
{
    [CodigoDeContrato("CONCLUIDO", "Concluído")]
    Concluido = 1,

    /// <summary>Em alguma oferta, falta decidir quem fica com a última vaga. Não há lista de espera em nenhuma.</summary>
    [CodigoDeContrato("INTERROMPIDO_POR_EMPATE", "Interrompido por empate")]
    InterrompidoPorEmpate = 2,
}
