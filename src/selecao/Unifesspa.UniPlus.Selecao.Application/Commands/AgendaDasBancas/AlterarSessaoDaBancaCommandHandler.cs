namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

public static class AlterarSessaoDaBancaCommandHandler
{
    public static async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        AlterarSessaoDaBancaCommand command, PreparoDoMotivoDaRemarcacao preparo, TravasDaAgenda travas, AlteracaoDosDadosDaSessao alteracao, AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preparo);
        ArgumentNullException.ThrowIfNull(travas);
        ArgumentNullException.ThrowIfNull(alteracao);
        ArgumentNullException.ThrowIfNull(autoria);
        PedidoDeAlteracao pedido = PedidoDeAlteracao.De(command);
        MotivoDaRemarcacaoPreparado motivo = await preparo
            .PrepararAsync(command.MotivoDaRemarcacao, pedido.Recusas, cancellationToken).ConfigureAwait(false);
        await travas.TomarParaAlterarAsync(command.Sessao, cancellationToken).ConfigureAwait(false);
        return await alteracao.AlterarAsync(pedido, motivo, autoria.Autora(), autoria.Agora(), cancellationToken).ConfigureAwait(false);
    }
}
