namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public static class PedirListaDaChamadaCommandHandler
{
    // A conferência completa vem antes das travas; o registro trava e confere de novo o que pode ter mudado.
    public static Task<(Result<Guid> Resposta, IEnumerable<object> Mensagens)> Handle(
        PedirListaDaChamadaCommand command, ConferenciaDoPedidoDaLista conferencia, RegistroDoPedidoDoDocumento registro,
        IUserContext usuario, TimeProvider relogio, IUnitOfWork unidadeTrabalho, CancellationToken cancellationToken) =>
        ExecutarAsync(command, conferencia, registro, usuario, relogio, unidadeTrabalho, cancellationToken);

    internal static async Task<(Result<Guid> Resposta, IEnumerable<object> Mensagens)> ExecutarAsync(
        PedirListaDaChamadaCommand command, IConferenciaDoPedido<PedirListaDaChamadaCommand> conferencia,
        RegistroDoPedidoDoDocumento registro, IUserContext usuario, TimeProvider relogio, IUnitOfWork unidadeTrabalho,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(conferencia);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(unidadeTrabalho);
        Result<PedidoConferido> conferido = await conferencia
            .ConferirAsync(command, relogio.GetUtcNow().TruncadoEmMicrossegundos(), cancellationToken).ConfigureAwait(false);
        return conferido.IsFailure
            ? (Result<Guid>.ValidationFailure(conferido.Errors), [])
            : await RegistrarAsync(conferido.Value!, registro, usuario, unidadeTrabalho, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<Guid> Resposta, IEnumerable<object> Mensagens)> RegistrarAsync(
        PedidoConferido pedido, RegistroDoPedidoDoDocumento registro, IUserContext usuario, IUnitOfWork unidadeTrabalho,
        CancellationToken cancellationToken)
    {
        try
        {
            return await registro.RegistrarAsync(pedido, usuario, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            unidadeTrabalho.DescartarAlteracoesNaoSalvas();
            return (Result<Guid>.Failure(new DomainError(ConcorrenciaErrorCodes.Conflito,
                "O resultado da chamada mudou enquanto a lista era pedida. Repita o pedido.")), []);
        }
    }
}
