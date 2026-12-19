namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.ComponentModel;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Uma modalidade e os destinos ordenados para suas vagas remanejadas.</summary>
public sealed record LinhaDoQuadroInput(
    [property: Description("Código da modalidade; ausente ou nulo é recusado pelo domínio.")] string? ModalidadeCodigo,
    [property: Description("Destinos em ordem; ausente ou vazio indica que não há destinos.")] IReadOnlyList<string?>? Destinos);

/// <summary>Substitui integralmente a declaração de preenchimento das vagas; campos omitidos são apagados.</summary>
public sealed record DefinirPreenchimentoDasVagasCommand(
    Guid ProcessoSeletivoId,
    [property: Description("Regra de ocupação escolhida no catálogo.")] ReferenciaRegraInput? RegraDeOcupacao,
    [property: Description("Modalidades na ordem de ocupação.")] IReadOnlyList<string?>? OrdemDeOcupacao,
    [property: Description("Regra do quadro de remanejamento escolhida no catálogo.")] ReferenciaRegraInput? RegraDoQuadroDeRemanejamento,
    [property: Description("Linhas do quadro de remanejamento.")] IReadOnlyList<LinhaDoQuadroInput?>? QuadroDeRemanejamento,
    [property: Description("Regra do momento do remanejamento, quando declarada.")] ReferenciaRegraInput? RegraDoMomentoDoRemanejamento) : ICommand<Result>;
