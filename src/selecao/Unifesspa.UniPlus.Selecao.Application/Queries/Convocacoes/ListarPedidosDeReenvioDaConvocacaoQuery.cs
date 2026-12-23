namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed record ListarPedidosDeReenvioDaConvocacaoQuery(Guid ProcessoSeletivoId, Guid ConvocacaoId)
    : IQuery<Result<PedidosDeReenvioDaConvocacaoDto>>;
