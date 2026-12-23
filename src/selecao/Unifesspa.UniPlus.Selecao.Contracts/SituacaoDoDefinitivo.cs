namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O que há publicado como resultado definitivo de um processo.</summary>
public enum SituacaoDoDefinitivo
{
    /// <summary>Nenhum resultado definitivo publicado.</summary>
    SemDefinitivo = 0,

    /// <summary>Há resultado definitivo publicado, sem cálculo da classificação ligado a ele.</summary>
    SemCalculo = 1,

    /// <summary>Há resultado definitivo publicado e o cálculo de onde ele saiu.</summary>
    ComCalculo = 2,
}
