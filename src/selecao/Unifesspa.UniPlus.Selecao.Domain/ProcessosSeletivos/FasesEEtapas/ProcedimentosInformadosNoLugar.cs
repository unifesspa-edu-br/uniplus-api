namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// Os procedimentos de recurso de uma lista do documento, na ordem em que o autor os escreveu, com os dados que a leitura aceitou,
/// inclusive os da regra ou do recurso que a leitura retirou. <paramref name="Lugar"/> é a fase ou a etapa pela posição na ordem
/// padrão (<c>fases[1]</c>, <c>etapas[0]</c>), de onde sai o que o lugar declara; <paramref name="CampoNoDocumento"/> é a lista pelas
/// posições no documento (<c>etapas[2].recursos[1].procedimentos</c>), que as recusas apontam. Há uma entrada por recurso escrito,
/// mesmo sem procedimento; na fase, uma quando a regra de recurso foi escrita.
/// </summary>
public sealed record ProcedimentosInformadosNoLugar(string Lugar, string CampoNoDocumento, IReadOnlyList<ProcedimentoDeRecursoInformado> Informados);
