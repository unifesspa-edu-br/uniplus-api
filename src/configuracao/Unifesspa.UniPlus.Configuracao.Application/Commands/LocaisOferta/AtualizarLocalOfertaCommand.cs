namespace Unifesspa.UniPlus.Configuracao.Application.Commands.LocaisOferta;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Enderecos;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enderecos;
using Unifesspa.UniPlus.Kernel.Results;

/// <remarks>
/// <c>CidadeCodigoIbge</c>, <c>CidadeNome</c> e <c>CidadeUf</c> são
/// <c>string?</c>, não <c>string</c> (ADR-0125) — mesma justificativa de
/// <see cref="CriarLocalOfertaCommand"/>.
/// </remarks>
public sealed record AtualizarLocalOfertaCommand(
    Guid Id,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    [property: AceitaCodigosDe<TipoLocalOferta>] string? Tipo,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? CidadeCodigoIbge,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? CidadeNome,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? CidadeUf,
    Guid? CampusResponsavelId = null,
    EnderecoGeoInput? Endereco = null,
    string? CodigoEmec = null) : ICommand<Result>
{
    public DeclaracaoDoLocalDeOferta Declaracao(ReferenciaEnderecoGeo? endereco) =>
        new(Tipo, CampusResponsavelId, CidadeCodigoIbge, CidadeNome, CidadeUf, endereco, CodigoEmec);
}
