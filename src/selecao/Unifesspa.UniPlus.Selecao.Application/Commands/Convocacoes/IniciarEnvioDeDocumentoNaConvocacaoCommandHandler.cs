namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Domain.Interfaces;

using DTOs;

using Kernel.Results;

using Services;
using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>
/// Grava o documento e o arquivo pendente de um formulário de convocação e devolve a URL de envio. Trava a linha do processo
/// em modo compartilhado antes de qualquer leitura, como o rascunho do mesmo formulário.
/// </summary>
public static class IniciarEnvioDeDocumentoNaConvocacaoCommandHandler
{
    public static async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> Handle(
        IniciarEnvioDeDocumentoNaConvocacaoCommand command, IProcessoSeletivoRepository processos, AcessoAConvocacao acesso,
        InicioDoEnvioNaConvocacao inicio, IUserContext userContext, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(acesso);
        await processos.TravarParaLeituraAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<FormularioDeUmaConvocacao> pedido = await acesso.ObterFormularioAsync(
            command.ProcessoSeletivoId, command.Formulario, userContext, cancellationToken).ConfigureAwait(false);
        return pedido.IsFailure
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(pedido.Error!)
            : await IniciarEGravarAsync(pedido.Value!, command, inicio, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarEGravarAsync(
        FormularioDeUmaConvocacao pedido, IniciarEnvioDeDocumentoNaConvocacaoCommand command,
        InicioDoEnvioNaConvocacao inicio, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inicio);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await inicio.IniciarAsync(pedido, command, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return resultado;
        }
        return await GravarAsync(resultado, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> GravarAsync(
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return resultado;
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(AcessoAoDocumentoDaInscricao.InscricaoAlterada);
        }
    }
}
