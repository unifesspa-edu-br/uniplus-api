namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O que o cálculo apurou de uma edição do ENEM indicada pela pessoa candidata.</summary>
public enum SituacaoDaEdicaoComparada
{
    [CodigoDeContrato("VALIDA", "Válida")]
    Valida = 1,

    /// <summary>Tem resultado no INEP, mas alguma regra do edital a elimina.</summary>
    [CodigoDeContrato("ELIMINADA", "Eliminada")]
    Eliminada = 2,

    /// <summary>O INEP não devolveu resultado. Prevalece sobre a eliminação, que esta edição também pode ter.</summary>
    [CodigoDeContrato("SEM_RESULTADO", "Sem resultado no INEP")]
    SemResultado = 3,
}
