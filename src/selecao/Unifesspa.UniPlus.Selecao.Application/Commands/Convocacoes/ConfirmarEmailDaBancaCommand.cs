namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using DTOs;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

public sealed record ConfirmarEmailDaBancaCommand(Guid ProcessoSeletivoId, FormularioPedido Formulario, ConfirmarEmailRequest Request)
    : ICommand<Result<ConfirmacaoDoEmailDto>>;
