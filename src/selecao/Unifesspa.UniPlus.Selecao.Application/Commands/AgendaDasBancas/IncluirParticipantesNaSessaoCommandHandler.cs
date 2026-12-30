namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

public static class IncluirParticipantesNaSessaoCommandHandler
{
    public static async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        IncluirParticipantesNaSessaoCommand command, PreparoDoMotivoDaRemarcacao preparo, TravasDaAgenda travas, InclusaoDeParticipantesNaSessao inclusao, AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preparo);
        ArgumentNullException.ThrowIfNull(travas);
        ArgumentNullException.ThrowIfNull(inclusao);
        ArgumentNullException.ThrowIfNull(autoria);
        PedidoDeInclusao pedido = PedidoDeInclusao.De(command);
        MotivoDaRemarcacaoPreparado motivo = await preparo
            .PrepararAsync(command.MotivoDaRemarcacao, pedido.Recusas, cancellationToken).ConfigureAwait(false);
        await travas.TomarAsync(pedido.Alvo, pedido.Participantes.AConsultar, cancellationToken).ConfigureAwait(false);
        return await inclusao.IncluirAsync(pedido, motivo, autoria.Autora(), autoria.Agora(), cancellationToken).ConfigureAwait(false);
    }
}
