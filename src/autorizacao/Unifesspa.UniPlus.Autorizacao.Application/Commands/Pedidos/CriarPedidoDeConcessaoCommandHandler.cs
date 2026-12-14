namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.RevisoesDasConcessoes;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler da criação: a conferência é de <see cref="ConferenciaDoNovoPedido"/>, e a gravação com os avisos, de
/// <see cref="GravacaoDoNovoPedido"/>. A revisão das concessões vencida e ainda não materializada é materializada antes da
/// trava do perfil.
/// </summary>
public static class CriarPedidoDeConcessaoCommandHandler
{
    public static Task Before(CriarPedidoDeConcessaoCommand command, MaterializacaoPrevia previa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(previa);

        return command.PerfilId is { } perfilId ? previa.GarantirAsync(perfilId, cancellationToken) : Task.CompletedTask;
    }

    public static async Task<(Result<PedidoDeConcessaoDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        CriarPedidoDeConcessaoCommand command,
        ConferenciaDoNovoPedido conferencia,
        GravacaoDoNovoPedido gravacao,
        IUserContext userContext,
        IRegistroDePedidosDeEmail registro,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(conferencia);
        ArgumentNullException.ThrowIfNull(gravacao);
        ArgumentNullException.ThrowIfNull(userContext);
        (Result<PedidoDeConcessaoDto> resposta, IEnumerable<object> mensagens) = await ConferirEGravarAsync(command, conferencia, gravacao, userContext, cancellationToken).ConfigureAwait(false);
        return (resposta, await registro.ConverterAsync(mensagens, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<(Result<PedidoDeConcessaoDto> Resposta, IEnumerable<object> Mensagens)> ConferirEGravarAsync(
        CriarPedidoDeConcessaoCommand command, ConferenciaDoNovoPedido conferencia, GravacaoDoNovoPedido gravacao,
        IUserContext userContext, CancellationToken cancellationToken)
    {
        if (IdentidadeDoToken.PessoaDe(userContext) is not { } solicitante)
        {
            return (Result<PedidoDeConcessaoDto>.Failure(PedidoHandlerErros.AutorNaoIdentificado()), []);
        }

        Result<NovoPedido> conferido = await conferencia.ConferirAsync(command, solicitante, cancellationToken).ConfigureAwait(false);
        return conferido.IsFailure
            ? (Result<PedidoDeConcessaoDto>.ValidationFailure(conferido.Errors), [])
            : await gravacao.GravarAsync(conferido.Value!, cancellationToken).ConfigureAwait(false);
    }
}
