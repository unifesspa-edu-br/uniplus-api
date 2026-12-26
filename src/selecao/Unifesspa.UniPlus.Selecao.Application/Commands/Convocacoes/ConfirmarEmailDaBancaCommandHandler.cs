namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using DTOs;

using Kernel.Results;

using Services.ConfirmacaoDoEmail;
using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

public static class ConfirmarEmailDaBancaCommandHandler
{
    public static async Task<Result<ConfirmacaoDoEmailDto>> Handle(
        ConfirmarEmailDaBancaCommand command,
        AcessoAoCodigoDoEmail acesso,
        ConferenciaDoCodigoDaConvocacao conferencia,
        LeituraDaConfirmacaoDoEmail leitura,
        IUserContext userContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(conferencia);
        ArgumentNullException.ThrowIfNull(leitura);
        Result<FormularioDeUmaConvocacao> pedido = await acesso
            .ObterFormularioAsync(command.ProcessoSeletivoId, command.Formulario, userContext, cancellationToken).ConfigureAwait(false);
        Result conferido = pedido.IsFailure
            ? Result.ValidationFailure(pedido.Errors)
            : await conferencia
                .ConferirAsync(pedido.Value!, command.Request.Codigo, userContext, cancellationToken).ConfigureAwait(false);

        return conferido.IsFailure
            ? Result<ConfirmacaoDoEmailDto>.ValidationFailure(conferido.Errors)
            : await leitura.ResponderAsync(pedido.Value!, cancellationToken).ConfigureAwait(false);
    }
}
