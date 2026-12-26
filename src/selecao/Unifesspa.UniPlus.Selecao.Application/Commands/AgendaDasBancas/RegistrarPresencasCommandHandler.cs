namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

public static class RegistrarPresencasCommandHandler
{
    public static async Task<Result<SessaoDaBancaGravadaDto>> Handle(RegistrarPresencasCommand command, PreparoDasPresencas preparo,
        TravasDaAgenda travas, RegistroDasPresencas registro, AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preparo);
        ArgumentNullException.ThrowIfNull(travas);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(autoria);
        PresencasPreparadas pedido = await preparo.PrepararAsync(command, cancellationToken).ConfigureAwait(false);
        await travas.TomarParaRegistrarPresencasAsync(command.Sessao, cancellationToken).ConfigureAwait(false);
        return await registro.RegistrarAsync(pedido, autoria.Autora(), autoria.Agora(), cancellationToken).ConfigureAwait(false);
    }
}
