namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

public sealed record ListarConflitosDoRetornoDoInepQuery(Guid ProcessoSeletivoId, Guid EtapaProcessoId,
    string Edicao, Guid VersaoConfiguracaoAutorizadaId) : IQuery<Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>>;
