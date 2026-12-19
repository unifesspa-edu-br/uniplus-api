namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>Consulta os motivos da indicação da nota.</summary>
public sealed record ListarMotivosDaIndicacaoDaNotaQuery : IQuery<IReadOnlyList<CodigoComRotulo<MotivoDaIndicacaoDaNota>>>;
