namespace Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class ConfirmarImportacaoDasNotasCommandHandler
{
    public static async Task<(Result<RegistroDaImportacaoConfirmada> Resposta, IEnumerable<object> Eventos)> Handle(
        ConfirmarImportacaoDasNotasCommand command, IProcessoSeletivoRepository processos, IComposicaoDaBancaRepository composicoes,
        ConfirmacaoDoFimDaImportacaoDasNotas confirmacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(composicoes);
        ArgumentNullException.ThrowIfNull(confirmacao);
        await processos.TravarParaCalcularAClassificacaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        await composicoes.TravarParaDecidirAsync(command.ProcessoSeletivoId, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        Result<RegistroDaImportacaoConfirmada> registro = await confirmacao.ConfirmarAsync(command, cancellationToken).ConfigureAwait(false);
        // Só a confirmação nova inicia o cálculo: a que já existia já o iniciou.
        return registro is { IsSuccess: true, Value: { Nova: true } nova }
            ? (registro, [new ImportacaoDasNotasConfirmada(command.ProcessoSeletivoId, nova.Confirmacao.Id)])
            : (registro, []);
    }
}
