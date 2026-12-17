namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

public sealed record ObterArquivoDaParteDoEnvioAoInepQuery(
    Guid ProcessoSeletivoId, Guid EtapaProcessoId, string Edicao, Guid VersaoConfiguracaoAutorizadaId, Guid EnvioId, int NumeroDaParte)
    : IQuery<Result<ArquivoDaParteDoEnvioDto>>;
