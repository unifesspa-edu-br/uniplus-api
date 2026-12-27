namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>O que a unidade precisa para encaminhar um recurso de chamada ou indicar a banca dele.</summary>
/// <param name="Decisao">A do modo automático ou, no manual e sem modo definido, a de que a unidade escolhe.</param>
/// <param name="Bancas">Nulas quando mudaram durante a leitura, ou quando não se acha a convocação ou a análise.</param>
/// <param name="Aptidao">A aptidão de cada banca; nula nos mesmos casos.</param>
internal sealed record RecursoDeChamadaParaAUnidade(
    DecisaoDoEncaminhamentoDaChamada Decisao, BancasDoRecurso? Bancas, AptidaoParaOJulgamento? Aptidao);
