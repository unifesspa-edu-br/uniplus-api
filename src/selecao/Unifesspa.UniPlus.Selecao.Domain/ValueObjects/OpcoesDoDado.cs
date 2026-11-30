namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>As opções e os limites de escolhas declarados para um dado do processo.</summary>
public sealed record OpcoesDoDado(
    string DadoCodigo,
    IReadOnlyList<OpcaoDeclaradaFato> Opcoes,
    int? QuantidadeMinimaDeEscolhas,
    int? QuantidadeMaximaDeEscolhas);
