namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

public sealed record ObterArquivoDaParteDoEnvioAoInepQuery(
    Guid ProcessoSeletivoId, Guid EtapaProcessoId, string Edicao, AtoAutorizadoDaBanca AtoAutorizado, Guid EnvioId, int NumeroDaParte)
    : IQuery<Result<ArquivoDaParteDoEnvioDto>>;
