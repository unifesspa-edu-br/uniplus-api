namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Como a etapa ou a fase resolve a divisão de votos entre a avaliação e o recurso.</summary>
public enum RegraDeDivisaoDeVotos
{
    [CodigoDeContrato(
        "RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA",
        "Resultado favorável à pessoa candidata",
        Descricao = "Na divisão de votos, vale o resultado favorável à pessoa candidata.")]
    ResultadoFavoravelAPessoaCandidata = 1,
}
