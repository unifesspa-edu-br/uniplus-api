namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// De onde o dado vem no processo: a fase em que o catálogo o situa, as fases dos formulários que o coletam e os dados de que
/// o valor dele depende. É o que a pergunta "em que fase o dado fica conhecido" precisa saber, venha a configuração da
/// declaração do edital ou da cópia congelada com ele.
/// </summary>
internal interface IOrigensDoDado
{
    /// <summary>As fases do cronograma do processo.</summary>
    IReadOnlyCollection<FaseCronograma> Cronograma { get; }

    /// <summary>O código da fase em que o catálogo situa o dado, ou nulo quando não o situa.</summary>
    string? CodigoDaFaseDoCatalogo(string dado);

    /// <summary>As fases dos formulários que coletam o dado.</summary>
    IEnumerable<FaseCronograma> FasesDosFormulariosQueColetam(string dado);

    /// <summary>Os dados de que o valor do dado depende: os que o derivam e, no agregado de grupo repetível, o dado de membro.</summary>
    IEnumerable<string> Dependencias(string dado);
}
