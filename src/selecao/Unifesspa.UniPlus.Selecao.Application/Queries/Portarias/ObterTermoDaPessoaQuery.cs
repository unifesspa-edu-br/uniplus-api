namespace Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed record ObterTermoDaPessoaQuery(Guid ProcessoId, Guid PortariaId, Guid PessoaId) : IQuery<Result<EnderecoDoTermoDto>>;
