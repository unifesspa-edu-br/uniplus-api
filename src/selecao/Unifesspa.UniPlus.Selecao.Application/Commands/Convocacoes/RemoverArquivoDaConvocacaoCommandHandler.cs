namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Domain.Interfaces;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>
/// Remove o arquivo e confirma a remoção com a agenda de limpeza. Trava a linha do processo em modo compartilhado antes de
/// qualquer leitura, como o rascunho do mesmo formulário.
/// </summary>
public static class RemoverArquivoDaConvocacaoCommandHandler
{
    public static async Task<Result> Handle(
        RemoverArquivoDaConvocacaoCommand command, IProcessoSeletivoRepository processos, AcessoAConvocacao acesso,
        ArquivoEnviadoNaConvocacao arquivoEnviado, IUserContext userContext, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(acesso);
        await processos.TravarParaLeituraAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<FormularioDeUmaConvocacao> pedido = await acesso.ObterFormularioAsync(
            command.ProcessoSeletivoId, command.Formulario, userContext, cancellationToken).ConfigureAwait(false);
        return pedido.IsFailure
            ? Result.Failure(pedido.Error!)
            : await RemoverEGravarAsync(pedido.Value!, command.ArquivoId, arquivoEnviado, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverEGravarAsync(
        FormularioDeUmaConvocacao pedido, Guid arquivoId, ArquivoEnviadoNaConvocacao arquivoEnviado,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arquivoEnviado);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result resultado = await arquivoEnviado.RemoverAsync(pedido, arquivoId, cancellationToken).ConfigureAwait(false);
        if (resultado.IsSuccess)
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        return resultado;
    }
}
