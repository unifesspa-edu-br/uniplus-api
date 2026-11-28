namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Instituicoes;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Enderecos;

/// <summary>
/// Edita os dados regulatórios e o vínculo com a reitoria da Instituição
/// existente. A referência de cidade da sede é opcional (all-or-nothing): o trio
/// <c>CidadeCodigoIbge</c>/<c>CidadeNome</c>/<c>CidadeUf</c> viaja no payload; a
/// proveniência/frescura do display cache é recarimbada server-side pelo handler
/// apenas quando o trio muda (ADR-0090).
/// </summary>
/// <remarks>
/// Os cinco campos obrigatórios e os demais, de valor padrão nulo, seguem a justificativa de
/// <see cref="CriarInstituicaoCommand"/> (ADR-0125).
/// </remarks>
public sealed record AtualizarInstituicaoCommand(
    Guid Id,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? CodigoEmec,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Nome,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Sigla,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? OrganizacaoAcademica,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? CategoriaAdministrativa,
    string? Cnpj = null,
    string? Mantenedora = null,
    string? CodigoMantenedoraEmec = null,
    string? Situacao = null,
    string? AtoCredenciamento = null,
    string? AtoRecredenciamento = null,
    string? ConceitoInstitucional = null,
    string? Igc = null,
    string? Website = null,
    EnderecoGeoInput? Endereco = null,
    string? CidadeCodigoIbge = null,
    string? CidadeNome = null,
    string? CidadeUf = null,
    Guid? UnidadeRaizId = null) : ICommand<Result>, IDadosDaInstituicaoDoComando;
