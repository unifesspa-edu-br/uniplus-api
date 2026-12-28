namespace Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record ObterPortariaQuery(Guid ProcessoId, Guid PortariaId) : IQuery<Result<PortariaNaRevisao>>;

public sealed record PortariaNaRevisao(PortariaDto Portaria, RevisaoDoRegistro Revisao);
