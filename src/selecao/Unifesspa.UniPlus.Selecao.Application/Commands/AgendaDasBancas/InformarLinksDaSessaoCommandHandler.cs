namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

public static class InformarLinksDaSessaoCommandHandler
{
    public static async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> Handle(InformarLinksDaSessaoCommand command, TravasDaAgenda travas,
        InformacaoDosLinksDaSessao informacao, AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(travas);
        ArgumentNullException.ThrowIfNull(informacao);
        ArgumentNullException.ThrowIfNull(autoria);
        await travas.TomarAsync(command.Sessao, participantes: [], cancellationToken).ConfigureAwait(false);
        return await informacao.InformarAsync(command, autoria.Autora(), autoria.Agora(), cancellationToken).ConfigureAwait(false);
    }
}
