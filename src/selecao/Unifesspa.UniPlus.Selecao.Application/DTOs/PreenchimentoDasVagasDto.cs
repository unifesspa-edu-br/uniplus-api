namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Uma modalidade e os destinos de suas vagas.</summary>
public sealed record LinhaDeRemanejamentoDto(string ModalidadeCodigo, IReadOnlyList<string> Destinos);

/// <summary>Regras e ordem de preenchimento das vagas.</summary>
public sealed record PreenchimentoDasVagasDto(
    ReferenciaRegraDto RegraDeOcupacao,
    IReadOnlyList<string> OrdemDeOcupacao,
    ReferenciaRegraDto RegraDoQuadroDeRemanejamento,
    IReadOnlyList<LinhaDeRemanejamentoDto> QuadroDeRemanejamento,
    ReferenciaRegraDto? RegraDoMomentoDoRemanejamento);
