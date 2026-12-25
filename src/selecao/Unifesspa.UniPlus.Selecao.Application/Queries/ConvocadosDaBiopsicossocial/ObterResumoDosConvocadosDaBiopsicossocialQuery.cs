namespace Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

/// <summary>As quantidades dos convocados de uma chamada para a avaliação biopsicossocial e as opções dos filtros.</summary>
public sealed record ObterResumoDosConvocadosDaBiopsicossocialQuery(ChamadaDaBiopsicossocial Chamada)
    : IQuery<Result<ResumoDosConvocadosDaBiopsicossocialDto>>;
