namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Como uma pessoa candidata ficou num curso que escolheu, num cálculo da classificação, na ordem em que as situações se aplicam.</summary>
public enum SituacaoNoCurso
{
    [CodigoDeContrato("ELIMINADA", "Eliminada")]
    Eliminada = 1,

    /// <summary>Ocupou vaga neste curso.</summary>
    [CodigoDeContrato("CLASSIFICADA", "Classificada")]
    Classificada = 2,

    /// <summary>Disputa a última vaga com quem empatou, sem critério que as separe.</summary>
    [CodigoDeContrato("EM_DISPUTA", "Em disputa pela última vaga")]
    EmDisputa = 3,

    [CodigoDeContrato("LISTA_DE_ESPERA", "Na lista de espera")]
    ListaDeEspera = 4,

    [CodigoDeContrato("CLASSIFICADA_EM_OUTRO_CURSO", "Classificada em outro curso")]
    ClassificadaEmOutroCurso = 5,

    /// <summary>O cálculo não chegou ao fim: ainda não se sabe se a pessoa terá vaga.</summary>
    [CodigoDeContrato("RESULTADO_NAO_DEFINIDO", "Resultado ainda não definido")]
    ResultadoNaoDefinido = 6,

    /// <summary>O cálculo chegou ao fim, e a pessoa ficou sem vaga e fora da lista de espera deste curso.</summary>
    [CodigoDeContrato("NAO_CLASSIFICADA", "Não classificada")]
    NaoClassificada = 7,
}
