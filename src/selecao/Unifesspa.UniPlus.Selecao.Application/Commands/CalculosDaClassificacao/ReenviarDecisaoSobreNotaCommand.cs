namespace Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

public sealed record ReenviarDecisaoSobreNotaCommand(Guid ProcessoSeletivoId, ItemDaClassificacao Item, Guid DecisaoId)
    : ICommand<Result<ReenvioDaDecisaoSobreNotaDto>>;
