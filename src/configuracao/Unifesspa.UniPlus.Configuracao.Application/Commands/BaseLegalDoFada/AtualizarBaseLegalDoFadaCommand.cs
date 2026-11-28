namespace Unifesspa.UniPlus.Configuracao.Application.Commands.BaseLegalDoFada;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record AtualizarBaseLegalDoFadaCommand(
    Guid Id,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    [AceitaCodigosDe<TipoInstrumentoNormativo>] string? TipoInstrumento,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Identificacao,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Descricao,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    IEnumerable<CriarMunicipioDaBaseLegalDoFadaCommand>? Municipios) : ICommand<Result>;
