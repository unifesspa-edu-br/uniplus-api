namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Um envio ao INEP da edição, com suas partes.</summary>
public sealed record ObterEnvioAoInepQuery(Guid ProcessoSeletivoId, Guid EtapaProcessoId, string Edicao, Guid VersaoConfiguracaoAutorizadaId, Guid EnvioId)
    : IQuery<Result<GeracaoDeEnvioDto>>;
