namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

public static class PedirDocumentoDoResultadoCommandHandler
{
    // A conferência completa vem antes das travas; o registro trava e confere de novo o que pode ter mudado.
    public static async Task<(Result<Guid> Resposta, IEnumerable<object> Mensagens)> Handle(
        PedirDocumentoDoResultadoCommand command, ConferenciaDoPedidoDoDocumento conferencia, RegistroDoPedidoDoDocumento registro,
        IUserContext usuario, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(conferencia);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(relogio);
        IConferenciaDoPedido<PedirDocumentoDoResultadoCommand> daClassificacao = conferencia;
        Result<PedidoConferido> conferido = await daClassificacao
            .ConferirAsync(command, relogio.GetUtcNow().TruncadoEmMicrossegundos(), cancellationToken).ConfigureAwait(false);
        return conferido.IsFailure
            ? (Result<Guid>.ValidationFailure(conferido.Errors), [])
            : await registro.RegistrarAsync(conferido.Value!, usuario, cancellationToken).ConfigureAwait(false);
    }
}
