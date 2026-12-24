namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>Uma edição do ENEM depois de aplicadas as regras de eliminação do processo.</summary>
/// <param name="Nota">
/// A nota que a edição daria na oferta, com e sem o acréscimo do Fator. Existe também na edição eliminada, que não concorre; é nula apenas na
/// edição sem resultado.
/// </param>
/// <param name="Eliminacoes">Todas as regras que atingem a edição, na ordem do processo.</param>
public sealed record EdicaoDoEnemComparada(
    EdicaoDoEnemNaOferta Edicao, NotaFinalDaOferta? Nota, IReadOnlyList<EliminacaoAtingida> Eliminacoes)
{
    /// <summary>O valor com que as edições são comparadas entre si. Só esta propriedade define qual é.</summary>
    public decimal? ValorComparado => Nota?.Valor;

    public bool Valida => Edicao.Media is not null && Eliminacoes.Count == 0;

    /// <summary>
    /// Se o INEP não devolveu resultado desta edição. A regra de falta em dia de prova também a atinge, mas a causa que se informa é esta.
    /// </summary>
    public bool SemResultadoNoInep => Edicao.Retorno.Forma == FormaDaEvidenciaDoInep.SemResultado;

    /// <summary>Se o zero da Redação vem da ausência nessa prova, e não de uma nota obtida.</summary>
    public bool FaltouARedacao =>
        Edicao.Areas.Any(static area => area.AreaCodigo == AreaDoEnem.Redacao && area.Situacao == SituacaoDaProvaNoEnem.Ausente);
}
