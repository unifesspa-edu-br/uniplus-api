namespace Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;

/// <summary>As chamadas do processo que têm convocados para a avaliação biopsicossocial.</summary>
public sealed record ListarChamadasDaBiopsicossocialQuery(Guid ProcessoSeletivoId) : IQuery<Result<ChamadasDaBiopsicossocialDto>>;
