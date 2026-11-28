namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Enderecos;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Endereço estruturado no payload de entrada (ADR-0096), espelhando o
/// <c>CepResolvidoDto</c> do Geo composto pelo front. Opcional na entidade; quando
/// presente, exige CEP + cidade (validados por
/// <c>ReferenciaEnderecoGeo</c>). O <c>displayAtualizadoEm</c> não viaja — é
/// carimbado server-side pelo handler.
/// Mantido byte-equivalente à cópia do módulo Configuração (ADR-0035).
/// </summary>
public sealed record EnderecoGeoInput(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Cep,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")]
    CidadeReferenciaInput? Cidade,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? NivelResolucao,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Origem,
    string? Logradouro = null,
    string? Numero = null,
    string? Complemento = null,
    string? Bairro = null,
    string? Distrito = null,
    decimal? Latitude = null,
    decimal? Longitude = null);
