namespace Unifesspa.UniPlus.Selecao.Application.Queries.CapacidadesNaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Consulta o que a pessoa pode fazer, pelas bancas do processo, nos atos que dependem de designação.</summary>
public sealed record ObterCapacidadesNaBancaQuery(Guid ProcessoSeletivoId) : IQuery<Result<CapacidadesNaBancaDto>>;
