namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Enderecos;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Endereço estruturado no payload de entrada (ADR-0096), espelhando o
/// <c>CepResolvidoDto</c> do Geo composto pelo front. Opcional na entidade; quando
/// presente, exige CEP + cidade (validados por
/// <c>ReferenciaEnderecoGeo</c>). O <c>displayAtualizadoEm</c> não viaja — é
/// carimbado server-side pelo handler.
/// </summary>
public sealed record EnderecoGeoInput(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Cep,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    CidadeReferenciaInput? Cidade,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? NivelResolucao,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Origem,
    string? Logradouro = null,
    string? Numero = null,
    string? Complemento = null,
    string? Bairro = null,
    string? Distrito = null,
    decimal? Latitude = null,
    decimal? Longitude = null);
