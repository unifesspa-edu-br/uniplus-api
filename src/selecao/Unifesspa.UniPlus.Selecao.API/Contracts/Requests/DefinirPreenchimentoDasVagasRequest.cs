namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

/// <summary>Substitui integralmente o preenchimento das vagas: campo omitido é apagado.
/// Uma linha sem destinos ou com lista vazia fica sem destino.</summary>
public sealed record DefinirPreenchimentoDasVagasRequest(
    [property: Description("Regra da ordem de ocupação escolhida no catálogo.")] ReferenciaRegraInput? RegraDeOcupacao = null,
    [property: Description("Códigos das modalidades na ordem de ocupação.")] IReadOnlyList<string?>? OrdemDeOcupacao = null,
    [property: Description("Regra do quadro de remanejamento escolhida no catálogo.")] ReferenciaRegraInput? RegraDoQuadroDeRemanejamento = null,
    [property: Description("Linhas do quadro; destinos ausentes ou vazios indicam que a linha não tem destino.")] IReadOnlyList<LinhaDoQuadroInput?>? QuadroDeRemanejamento = null,
    [property: Description("Regra do momento do remanejamento, quando houver.")] ReferenciaRegraInput? RegraDoMomentoDoRemanejamento = null)
{
    internal DefinirPreenchimentoDasVagasCommand ParaComando(Guid id) => new(id, RegraDeOcupacao, OrdemDeOcupacao,
        RegraDoQuadroDeRemanejamento, QuadroDeRemanejamento, RegraDoMomentoDoRemanejamento);
}
