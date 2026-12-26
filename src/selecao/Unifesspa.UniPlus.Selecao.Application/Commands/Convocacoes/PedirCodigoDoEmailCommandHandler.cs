namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using DTOs;

using Kernel.Results;

using Services.ConfirmacaoDoEmail;
using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

public static class PedirCodigoDoEmailCommandHandler
{
    public static async Task<(Result<ConfirmacaoDoEmailDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        PedirCodigoDoEmailCommand command,
        AcessoAoCodigoDoEmail acesso,
        PedidoDeCodigoDaConvocacao pedidoDeCodigo,
        LeituraDaConfirmacaoDoEmail leitura,
        IUserContext userContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(pedidoDeCodigo);
        ArgumentNullException.ThrowIfNull(leitura);
        Result<FormularioDeUmaConvocacao> pedido = await acesso
            .ObterFormularioAsync(command.ProcessoSeletivoId, command.Formulario, userContext, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<object>> enviado = pedido.IsFailure
            ? Result<IReadOnlyList<object>>.ValidationFailure(pedido.Errors)
            : await pedidoDeCodigo
                .PedirAsync(pedido.Value!, command.Request.Endereco, userContext, cancellationToken).ConfigureAwait(false);

        return enviado.IsFailure
            ? (Result<ConfirmacaoDoEmailDto>.ValidationFailure(enviado.Errors), [])
            : (await leitura.ResponderAsync(pedido.Value!, cancellationToken).ConfigureAwait(false), enviado.Value!);
    }
}
