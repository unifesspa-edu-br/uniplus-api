namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using DTOs;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

public sealed record PedirCodigoDoEmailCommand(Guid ProcessoSeletivoId, FormularioPedido Formulario, PedirCodigoDoEmailRequest Request)
    : ICommand<Result<ConfirmacaoDoEmailDto>>;
