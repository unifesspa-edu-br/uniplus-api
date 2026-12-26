namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Domain.Interfaces;

using DTOs;

using Kernel.Results;

using Services.ConfirmacaoDoEmail;
using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

/// <summary>
/// Guarda o rascunho de um formulário de convocação. Trava a linha do processo em modo compartilhado antes de qualquer
/// leitura: quem altera o período da chamada a trava em modo exclusivo, então ou o rascunho decide primeiro, ou espera e
/// decide pelo período novo.
/// </summary>
public static class SalvarRascunhoDaConvocacaoCommandHandler
{
    public static async Task<Result<FormularioDaConvocacaoDto>> Handle(
        SalvarRascunhoDaConvocacaoCommand command,
        IProcessoSeletivoRepository processos,
        AcessoAConvocacao acesso,
        SalvamentoDoRascunhoDaConvocacao salvamento,
        LeituraDaConfirmacaoDoEmail formularioComConfirmacao,
        IUserContext userContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(salvamento);
        ArgumentNullException.ThrowIfNull(formularioComConfirmacao);
        await processos.TravarParaLeituraAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<FormularioDeUmaConvocacao> pedido = await acesso.ObterFormularioAsync(
            command.ProcessoSeletivoId, command.Formulario, userContext, cancellationToken).ConfigureAwait(false);
        Result<FormularioDeUmaConvocacao> salvo = pedido.IsFailure ? pedido : await salvamento.SalvarAsync(
            pedido.Value!, command.Request, command.Precondicao, userContext, cancellationToken).ConfigureAwait(false);
        return salvo.IsFailure
            ? Result<FormularioDaConvocacaoDto>.ValidationFailure(salvo.Errors)
            : await formularioComConfirmacao.AbrirFormularioAsync(salvo.Value!, cancellationToken).ConfigureAwait(false);
    }
}
