namespace Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

public sealed record DescartarCorrecaoPendenteCommand(Guid ProcessoSeletivoId) : ICommand<Result>;
