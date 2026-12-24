namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

public static class IncluirParticipantesNaSessaoCommandHandler
{
    public static async Task<Result<SessaoDaBancaGravadaDto>> Handle(IncluirParticipantesNaSessaoCommand command, TravasDaAgenda travas,
        InclusaoDeParticipantesNaSessao inclusao, AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(travas);
        ArgumentNullException.ThrowIfNull(inclusao);
        ArgumentNullException.ThrowIfNull(autoria);
        ParticipantesNoPedido participantes = ParticipantesNoPedido.De(command.Participantes);
        await travas.TomarAsync(command.Sessao, participantes.AConsultar, cancellationToken).ConfigureAwait(false);
        return await inclusao.IncluirAsync(command.Sessao, participantes, autoria.Autora(), autoria.Agora(), cancellationToken).ConfigureAwait(false);
    }
}
