namespace Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

public sealed record ConsultarApuracaoDaHomologacaoResult(IReadOnlyList<ApuracaoDaInscricaoDto> Itens,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int Total, Guid VersaoRegenteId, int Ciclo, bool ResultadoPublicado);
