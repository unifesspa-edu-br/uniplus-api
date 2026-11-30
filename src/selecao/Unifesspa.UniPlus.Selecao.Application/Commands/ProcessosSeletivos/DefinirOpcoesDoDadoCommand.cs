namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.ComponentModel;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Substitui integralmente as opções e as quantidades mínima e máxima de escolhas que o processo configura
/// para um dado cujas opções vêm do processo. A ordem da lista é a ordem de exibição. A lista, o código e o
/// rótulo de cada opção ausentes ou nulos são recusados (422); as quantidades ausentes ficam sem configuração.
/// </summary>
public sealed record DefinirOpcoesDoDadoCommand(
    Guid ProcessoSeletivoId,
    string DadoCodigo,
    IReadOnlyList<OpcaoDoDadoInput>? Opcoes,
    int? QuantidadeMinimaDeEscolhas = null,
    int? QuantidadeMaximaDeEscolhas = null) : ICommand<Result>;

/// <summary>Uma opção do dado: o código que a resposta cita e o rótulo exibido.</summary>
public sealed record OpcaoDoDadoInput(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Codigo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Rotulo);
