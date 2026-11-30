namespace Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O dado para manutenção, ativo ou desativado, com os valores de domínio.</summary>
public sealed record ObterDadoCandidatoParaManutencaoQuery(Guid Id) : IQuery<Result<DadoDeManutencaoDto>>;
