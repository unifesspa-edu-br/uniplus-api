namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>
/// Envia o formulário de uma convocação e confirma as respostas, os documentos e o comprovante na mesma transação. Trava a linha
/// do processo em modo compartilhado antes de qualquer leitura, como o rascunho: quem altera o período da chamada a trava em
/// modo exclusivo, então ou o envio decide primeiro, ou espera e decide pelo período novo. O envio confirmado pede o encaminhamento da
/// convocação às bancas, na mesma transação.
/// </summary>
public static class EnviarFormularioDaConvocacaoCommandHandler
{
    public static async Task<(Result<EnvioRegistrado> Resposta, IEnumerable<object> Mensagens)> Handle(
        EnviarFormularioDaConvocacaoCommand command,
        IProcessoSeletivoRepository processos,
        AcessoAConvocacao acesso,
        EnvioDoFormularioDaConvocacao envio,
        IUserContext userContext,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(envio);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        await processos.TravarParaLeituraAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<FormularioDeUmaConvocacao> pedido = await acesso.ObterFormularioAsync(
            command.ProcessoSeletivoId, command.Formulario, userContext, cancellationToken).ConfigureAwait(false);
        Result<EnvioRegistrado> registrado = pedido.IsFailure
            ? Result<EnvioRegistrado>.ValidationFailure(pedido.Errors)
            : await envio.EnviarAsync(pedido.Value!, command.Request, command.Precondicao, userContext, cancellationToken).ConfigureAwait(false);
        Result<EnvioRegistrado> confirmado = await ConfirmarAsync(registrado, unitOfWork, cancellationToken).ConfigureAwait(false);
        return (confirmado, confirmado.IsSuccess ? [Encaminhamento(command.ProcessoSeletivoId, confirmado.Value!.Revisao)] : []);
    }

    private static EncaminharConvocacaoAsBancas Encaminhamento(Guid processoSeletivoId, RevisaoDoPreenchimentoDaConvocacao revisao) =>
        new(processoSeletivoId, revisao.InscricaoId, revisao.ConvocacaoId);

    // A rota tem chave de idempotência: o conflito vira recusa aqui, e o que não se salvou é descartado para a gravação
    // automática não o repetir (ADR-0119).
    private static async Task<Result<EnvioRegistrado>> ConfirmarAsync(
        Result<EnvioRegistrado> registrado, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result<EnvioRegistrado> confirmado = registrado.IsSuccess
            ? await SalvarAsync(registrado, unitOfWork, cancellationToken).ConfigureAwait(false)
            : registrado;
        if (confirmado.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
        }

        return confirmado;
    }

    private static async Task<Result<EnvioRegistrado>> SalvarAsync(
        Result<EnvioRegistrado> registrado, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return registrado;
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            return Result<EnvioRegistrado>.Failure(PreenchimentoAlterado.PorOutraOperacao);
        }
    }
}
