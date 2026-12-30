namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

public static class AgendarSessaoDaBancaCommandHandler
{
    public static async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        AgendarSessaoDaBancaCommand command, PreparoDoMotivoDaRemarcacao preparo, TravasDaAgenda travas, AgendamentoDaSessao agendamento, AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preparo);
        ArgumentNullException.ThrowIfNull(travas);
        ArgumentNullException.ThrowIfNull(agendamento);
        ArgumentNullException.ThrowIfNull(autoria);
        PedidoDeAgendamento pedido = PedidoDeAgendamento.De(command);
        MotivoDaRemarcacaoPreparado motivo = await preparo
            .PrepararAsync(command.MotivoDaRemarcacao, pedido.Recusas, cancellationToken).ConfigureAwait(false);
        await travas.TomarAsync(pedido.Banca, pedido.Participantes.AConsultar, cancellationToken).ConfigureAwait(false);
        return await agendamento.AgendarAsync(pedido, motivo, autoria.Autora(), autoria.Agora(), cancellationToken).ConfigureAwait(false);
    }
}
