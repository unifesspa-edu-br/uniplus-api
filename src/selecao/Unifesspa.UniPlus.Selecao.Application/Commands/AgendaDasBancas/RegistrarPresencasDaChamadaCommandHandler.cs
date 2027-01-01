namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegistrarPresencasDaChamadaCommandHandler
{
    public static async Task<Result<IReadOnlyList<SessaoDaBancaGravadaDto>>> Handle(RegistrarPresencasDaChamadaCommand command,
        PreparoDasPresencas preparo, TravasDaAgenda travas, RegistroDasPresencasDaChamada registro, AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preparo);
        ArgumentNullException.ThrowIfNull(travas);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(autoria);
        Result<IReadOnlyList<PresencasPedidas>> lidas = PresencasDaChamadaNoPedido.Ler(command, out FieldError[] gerais);
        if (lidas.IsFailure) return Result<IReadOnlyList<SessaoDaBancaGravadaDto>>.ValidationFailure(lidas.Errors);
        IReadOnlyList<PresencasPedidas> pedidas = lidas.Value!;
        FieldError[] recusas = [.. gerais, .. pedidas.SelectMany(static p => p.Recusas)];
        TextoSensivelCifrado? justificativa = await preparo.CifrarAsync(command.JustificativaDaCorrecao, recusas, cancellationToken).ConfigureAwait(false);
        await travas.TomarParaRegistrarPresencasAsync(command.ProcessoSeletivoId, command.Acesso.Ato.Vinculos.BancaId,
            [.. (command.Sessoes ?? []).Select(static s => s.SessaoId).OfType<Guid>().Where(static id => id != Guid.Empty)], cancellationToken).ConfigureAwait(false);
        return await registro.RegistrarAsync(command, pedidas, justificativa, autoria.Autora(), autoria.Agora(), gerais, cancellationToken).ConfigureAwait(false);
    }
}
