namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O critério de desempate do edital que pôs uma pessoa atrás de outra com a mesma nota, na ordem de uma oferta de curso.</summary>
/// <param name="Ordem">A ordem do critério no edital.</param>
/// <param name="Codigo">O código da regra de desempate no catálogo.</param>
/// <param name="AreaDoEnem">A área que separou as duas pessoas; nula nas regras que não comparam as áreas do ENEM.</param>
public sealed record CriterioQueDesempatou(int Ordem, string Codigo, string Versao, string? AreaDoEnem)
{
    /// <summary>Só o nome do tipo: o critério pode revelar a idade ou outra condição da pessoa.</summary>
    public override string ToString() => nameof(CriterioQueDesempatou);
}
