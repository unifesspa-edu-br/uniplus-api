namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Decisão de recurso sobre nota ainda não processada.</summary>
/// <param name="DecisaoId">Identificador da decisão.</param>
/// <param name="JulgamentoId">Identificador do julgamento.</param>
/// <param name="DecididaEm">Instante da decisão.</param>
/// <param name="Situacao">Situação da aplicação.</param>
/// <param name="Causa">Causa da necessidade de ação, quando houver.</param>
public sealed record DecisaoDeRecursoPorAplicarDto(Guid DecisaoId, Guid JulgamentoId, DateTimeOffset DecididaEm,
    CodigoComRotulo<SituacaoDaDecisaoPorAplicar> Situacao, CodigoComRotulo<CausaDaDecisaoPorAplicar>? Causa);
