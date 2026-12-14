namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Handler do aceite; a regra do aceite é de <see cref="AceiteDoPedido"/>.</summary>
public static class AceitarPedidoDeConcessaoCommandHandler
{
    public static async Task<(Result<PedidoDeConcessaoDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        AceitarPedidoDeConcessaoCommand command,
        AceiteDoPedido aceite,
        IUserContext userContext,
        IRegistroDePedidosDeEmail registro,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(aceite);
        ArgumentNullException.ThrowIfNull(userContext);

        (Result<PedidoDeConcessaoDto> resposta, IEnumerable<object> mensagens) = IdentidadeDoToken.PessoaDe(userContext) is { } pessoa
            ? await aceite.AceitarAsync(command.Id, pessoa, command.TermoVersaoApresentadaId, cancellationToken).ConfigureAwait(false)
            : (Result<PedidoDeConcessaoDto>.Failure(PedidoHandlerErros.AutorNaoIdentificado()), []);
        return (resposta, await registro.ConverterAsync(mensagens, cancellationToken).ConfigureAwait(false));
    }
}
