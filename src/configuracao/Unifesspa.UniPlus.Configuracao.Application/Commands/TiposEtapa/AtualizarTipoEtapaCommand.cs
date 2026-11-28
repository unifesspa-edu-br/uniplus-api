namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposEtapa;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O código não integra o comando porque é imutável. <c>Nome</c> é <c>string?</c>,
/// não <c>string</c> (ADR-0125) — ver justificativa equivalente em
/// <see cref="CriarTipoEtapaCommand"/>. Os <c>ConceitosAdmitidos</c> da <c>Avaliacao</c> substituem o conjunto inteiro.
/// </summary>
public sealed record AtualizarTipoEtapaCommand(
    Guid Id,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Nome,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    AvaliacaoDasEtapasInput? Avaliacao,
    string? Descricao = null) : ICommand<Result>;
