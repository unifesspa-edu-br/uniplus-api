namespace Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>O que está publicado de um item do edital no ciclo vigente dele.</summary>
public abstract record ResultadoPublicadoDoItem
{
    private ResultadoPublicadoDoItem() { }

    /// <summary>O item não tem publicação no ciclo vigente: nunca saiu, ou uma retificação declarou novo resultado e ele ainda não saiu de novo.</summary>
    public sealed record NaoPublicado : ResultadoPublicadoDoItem;

    /// <summary>O item está publicado, e o ato não tem cálculo da classificação ligado a ele.</summary>
    /// <param name="AtoId">O ato que vale hoje: a última correção ou, sem correção, a publicação original.</param>
    public sealed record SemCalculo(Guid AtoId) : ResultadoPublicadoDoItem;

    /// <summary>O item está publicado com um cálculo da classificação.</summary>
    /// <param name="AtoId">O ato que vale hoje: a última correção ou, sem correção, a publicação original.</param>
    /// <param name="CalculoId">O cálculo que esse ato publicou.</param>
    public sealed record ComCalculo(Guid AtoId, Guid CalculoId) : ResultadoPublicadoDoItem;
}
