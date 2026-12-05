namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler da aprovação; a regra da etapa é de <see cref="AprovacaoDoPedido"/>.
/// </summary>
public static class AprovarPedidoDeConcessaoCommandHandler
{
    public static Task<(Result<PedidoDeConcessaoDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        AprovarPedidoDeConcessaoCommand command,
        AprovacaoDoPedido aprovacao,
        IVerificadorDeAcesso verificador,
        IUserContext userContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(aprovacao);
        ArgumentNullException.ThrowIfNull(userContext);

        return aprovacao.AprovarAsync(command, verificador, IdentidadeDoToken.De(userContext), cancellationToken);
    }
}
