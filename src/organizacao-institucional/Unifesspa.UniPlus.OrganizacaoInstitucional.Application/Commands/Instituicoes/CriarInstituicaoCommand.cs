namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Instituicoes;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Enderecos;

/// <summary>
/// Cria a Instituição singleton. Rejeitado se já existe uma Instituição viva
/// (ADR-0055). A referência de cidade da sede é opcional (all-or-nothing)
/// e segue o padrão Geo (ADR-0090): o trio <c>CidadeCodigoIbge</c>/<c>CidadeNome</c>/
/// <c>CidadeUf</c> viaja no payload (composição no cliente); a proveniência
/// (<c>cidade_origem</c>) e o instante (<c>cidade_display_atualizado_em</c>) são
/// carimbados server-side pelo handler.
/// </summary>
/// <remarks>
/// Os cinco campos obrigatórios são <c>string?</c>, não <c>string</c> (ADR-0125):
/// nulos, para o campo ausente escapar do <c>[ApiController]</c> e chegar à validação
/// de domínio, que acumula toda violação no mesmo lote; marcados com
/// <c>[ObrigatorioNoContrato]</c>, para o contrato listá-los como obrigatórios e sem nulo.
/// Os demais campos têm valor padrão nulo: o contrato não os lista como obrigatórios, e a ausência vale como nulo.
/// </remarks>
public sealed record CriarInstituicaoCommand(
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
    Guid? UnidadeRaizId = null) : ICommand<Result<Guid>>, IDadosDaInstituicaoDoComando;
