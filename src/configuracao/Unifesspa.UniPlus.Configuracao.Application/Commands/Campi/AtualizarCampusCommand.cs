namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Campi;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Enderecos;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <remarks>
/// Campos obrigatórios são <c>string?</c>, não <c>string</c> — ver justificativa em
/// <see cref="CriarCampusCommand"/> (ADR-0125).
/// </remarks>
public sealed record AtualizarCampusCommand(
    Guid Id,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Sigla,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Nome,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? CidadeCodigoIbge,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? CidadeNome,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? CidadeUf,
    EnderecoGeoInput? Endereco = null,
    string? CodigoEmec = null) : ICommand<Result>;
