namespace Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

/// <summary>As quantidades por situação e as opções dos filtros das pessoas de uma análise.</summary>
public sealed record ObterResumoDasConvocacoesDaAnaliseQuery(FaseNaIndicacao Fase, FiltrosPedidosDasConvocacoes Filtros)
    : IQuery<Result<ResumoDasConvocacoesDaAnaliseDto>>;
