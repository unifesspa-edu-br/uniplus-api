namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Domain.Interfaces;

using DTOs;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>
/// Confirma o envio e devolve o pedido de verificação na mesma transação do arquivo. Trava a linha do processo em modo
/// compartilhado antes de qualquer leitura, como o rascunho do mesmo formulário.
/// </summary>
public static class ConfirmarEnvioDeDocumentoNaConvocacaoCommandHandler
{
    public static async Task<(Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        ConfirmarEnvioDeDocumentoNaConvocacaoCommand command, IProcessoSeletivoRepository processos, AcessoAConvocacao acesso,
        ArquivoEnviadoNaConvocacao arquivoEnviado, IUserContext userContext, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(acesso);
        await processos.TravarParaLeituraAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<FormularioDeUmaConvocacao> pedido = await acesso.ObterFormularioAsync(
            command.ProcessoSeletivoId, command.Formulario, userContext, cancellationToken).ConfigureAwait(false);
        return pedido.IsFailure
            ? (Result<ArquivoDaApresentacaoDto>.Failure(pedido.Error!), [])
            : await ConfirmarEGravarAsync(pedido.Value!, command, arquivoEnviado, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens)> ConfirmarEGravarAsync(
        FormularioDeUmaConvocacao pedido, ConfirmarEnvioDeDocumentoNaConvocacaoCommand command,
        ArquivoEnviadoNaConvocacao arquivoEnviado, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arquivoEnviado);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<ArquivoDoFormulario> confirmado = await arquivoEnviado.ConfirmarAsync(pedido, command.ArquivoId, command.ETag, cancellationToken).ConfigureAwait(false);
        if (confirmado.IsFailure)
        {
            return (Result<ArquivoDaApresentacaoDto>.ValidationFailure(confirmado.Errors), []);
        }
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return await arquivoEnviado.ResponderAsync(confirmado.Value!, cancellationToken).ConfigureAwait(false);
    }
}
