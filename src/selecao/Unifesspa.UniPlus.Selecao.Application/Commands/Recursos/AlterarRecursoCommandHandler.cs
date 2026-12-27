namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Trava a linha do processo em modo compartilhado antes de qualquer leitura (UNI-REQ-0382) e confirma o recebimento na mesma
/// transação, junto com o aviso que abre o julgamento.
/// </summary>
public static class AlterarRecursoCommandHandler
{
    public static async Task<(Result<RecursoRecebidoDto> Resposta, IEnumerable<object> Eventos)> Handle(
        AlterarRecursoCommand command,
        IProcessoSeletivoRepository processos,
        ConferenciaDoRecurso conferencia,
        RecebimentoDoRecurso recebimento,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(conferencia);
        ArgumentNullException.ThrowIfNull(recebimento);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        await processos.TravarParaLeituraAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<PedidoDeRecurso> pedido = await conferencia
            .LerAsync(command.ProcessoSeletivoId, command.PrazoId, command.Request, "alterar o recurso", cancellationToken).ConfigureAwait(false);
        Result<VersaoRecebida> recebida = pedido.IsFailure
            ? Result<VersaoRecebida>.ValidationFailure(pedido.Errors)
            : await recebimento.AlterarAsync(pedido.Value!, command.Precondicao, cancellationToken).ConfigureAwait(false);

        return await ConfirmacaoDoRecurso.ConfirmarAsync(command.ProcessoSeletivoId, recebida, unitOfWork, cancellationToken).ConfigureAwait(false);
    }
}
