namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Como o recurso da fase ou da etapa é aberto em relação aos resultados preliminares publicados.</summary>
public enum FormaDeAberturaDoRecurso
{
    [CodigoDeContrato(
        "RESULTADO_PRELIMINAR_CONSOLIDADO",
        "Resultado preliminar consolidado",
        Descricao = "O recurso se abre a partir do resultado preliminar consolidado, publicado em um único ato.")]
    ResultadoPreliminarConsolidado = 1,

    [CodigoDeContrato(
        "RESULTADO_POR_BANCA",
        "Resultado por banca",
        Descricao = "Cada banca publica o seu resultado preliminar, e cada um abre o seu próprio prazo de recurso.")]
    ResultadoPorBanca = 2,
}
