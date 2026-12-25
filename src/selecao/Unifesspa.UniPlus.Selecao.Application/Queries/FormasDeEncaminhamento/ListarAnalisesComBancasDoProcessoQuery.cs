namespace Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Todas as análises com bancas que a versão vigente do edital declara, em todas as fases e etapas.</summary>
public sealed record ListarAnalisesComBancasDoProcessoQuery(Guid ProcessoId) : IQuery<Result<AnalisesComBancasDoProcessoDto>>;
