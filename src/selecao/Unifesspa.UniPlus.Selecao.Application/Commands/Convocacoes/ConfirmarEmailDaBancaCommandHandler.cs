namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Domain.Interfaces;

using DTOs;

using Kernel.Results;

using Services.ConfirmacaoDoEmail;
using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

public sealed class ConfirmarEmailDaBancaCommandHandler(
    AcessoAoCodigoDoEmail acesso, ConferenciaDoCodigoDaConvocacao conferencia, LeituraDaConfirmacaoDoEmail leitura,
    IAgendaDasBancasRepository agenda, TimeProvider relogio)
{
    public async Task<(Result<ConfirmacaoDoEmailDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        ConfirmarEmailDaBancaCommand command, IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Result<FormularioDeUmaConvocacao> pedido = await acesso
            .ObterFormularioAsync(command.ProcessoSeletivoId, command.Formulario, userContext, cancellationToken).ConfigureAwait(false);
        Result<ResultadoDaConfirmacaoDoEmail> conferido = pedido.IsFailure ? Result<ResultadoDaConfirmacaoDoEmail>.ValidationFailure(pedido.Errors)
            : await conferencia.ConferirAsync(pedido.Value!, command.Request.Codigo, userContext, cancellationToken).ConfigureAwait(false);
        if (conferido.IsFailure) return (Result<ConfirmacaoDoEmailDto>.ValidationFailure(conferido.Errors), []);
        Result<ConfirmacaoDoEmailDto> resposta = await leitura.ResponderAsync(pedido.Value!, cancellationToken).ConfigureAwait(false);
        return (resposta, resposta.IsFailure || conferido.Value == ResultadoDaConfirmacaoDoEmail.JaConfirmado
            ? [] : await PedirConvitesAsync(command, cancellationToken).ConfigureAwait(false));
    }

    private async Task<IEnumerable<object>> PedirConvitesAsync(ConfirmarEmailDaBancaCommand command, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> bancas = await agenda.ListarBancasDaConvocacaoEmSessoesFuturasAsync(
            command.ProcessoSeletivoId, command.Formulario.ConvocacaoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return bancas.Count == 0 ? [] : [new RefazerConvitesDasBancas(command.ProcessoSeletivoId, bancas)];
    }
}
