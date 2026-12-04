namespace Unifesspa.UniPlus.Autorizacao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

public sealed record AceitePendenteDto(
    CodigoComRotulo<TipoDeTermoPendente> Tipo,
    VersaoDoTermoDto Versao,
    IReadOnlyList<PerfilComAceitePendenteDto> Perfis);
