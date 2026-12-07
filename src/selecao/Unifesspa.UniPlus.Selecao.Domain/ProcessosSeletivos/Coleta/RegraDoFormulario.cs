namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

/// <summary>
/// Uma regra de um formulário que cita dados, com o caminho dela dentro do formulário (<c>itens[0]</c>, <c>grupos[1].subitens[0]</c>),
/// as citações, o grupo repetível a que pertence, quando é regra de campo de grupo (UNI-REQ-0145, UNI-REQ-0146), a posição em que
/// só pode citar o que já é conhecido e, no campo de grupo, a ordem dele dentro do grupo.
/// </summary>
public sealed record RegraDoFormulario(
    string Caminho, IReadOnlyList<CitacaoDaRegra> Citacoes, string? GrupoProprio, long Posicao, int? OrdemNoGrupo = null)
{
    internal IReadOnlyList<string> CodigosNaColeta { get; init; } = [];
    internal string Identidade { get; init; } = string.Empty;
    internal int? IndiceDoGrupo { get; init; }

    /// <summary>Os dados citados, na ordem das citações.</summary>
    public IEnumerable<string> DadosCitados => Citacoes.Select(static citacao => citacao.Dado);
}
