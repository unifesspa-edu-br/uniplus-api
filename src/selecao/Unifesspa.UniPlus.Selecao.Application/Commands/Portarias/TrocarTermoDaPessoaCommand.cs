namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record TrocarTermoDaPessoaCommand(
    Guid ProcessoId, Guid PortariaId, Guid PessoaId, TermoEnviadoNaInclusao Termo) : ICommand<Result>;
