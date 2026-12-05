namespace Unifesspa.UniPlus.Selecao.Application.Commands.ModelosDeDocumento;

using Abstractions;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;

using DTOs;

using Kernel.Results;

using Mappings;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;

/// <summary>
/// Handler de <see cref="ConfirmarEnvioDoModeloDeDocumentoCommand"/>. Bloqueia o dono antes de qualquer leitura do
/// documento: a ordem dos bloqueios é a do rascunho, depois a do documento, a mesma de quem exclui ou publica o rascunho.
/// </summary>
public static class ConfirmarEnvioDoModeloDeDocumentoCommandHandler
{
    private static readonly ConfirmacaoDoArquivoEnviado.Recusas Recusas = new(
        ObjetoNaoEncontrado: new DomainError(
            ModeloDeDocumentoErrorCodes.ObjetoNaoEncontrado,
            "O arquivo ainda não foi enviado ao storage ou expirou antes da confirmação."),
        TamanhoExcedido: ModeloDeDocumento.TamanhoExcedido,
        StatusInvalido: new DomainError(
            ModeloDeDocumentoErrorCodes.StatusInvalidoParaConfirmacao, "Somente um modelo pendente pode ser confirmado."));

    public static async Task<Result<ModeloDeDocumentoDto>> Handle(
        ConfirmarEnvioDoModeloDeDocumentoCommand command,
        BloqueioCompartilhadoDoProcessoSeletivo bloqueio,
        IModeloDeDocumentoRepository modeloDeDocumentoRepository,
        IArquivoArmazenadoStorage storage,
        IUnitOfWork unitOfWork,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(bloqueio);
        ArgumentNullException.ThrowIfNull(modeloDeDocumentoRepository);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(clock);

        return await bloqueio.BloquearSeExisteAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false)
            ? await ConfirmarAsync(command, modeloDeDocumentoRepository, storage, unitOfWork, clock, cancellationToken).ConfigureAwait(false)
            : Result<ModeloDeDocumentoDto>.Failure(AcessoAoProcesso.NaoEncontrado());
    }

    private static async Task<Result<ModeloDeDocumentoDto>> ConfirmarAsync(
        ConfirmarEnvioDoModeloDeDocumentoCommand command, IModeloDeDocumentoRepository modeloDeDocumentoRepository,
        IArquivoArmazenadoStorage storage, IUnitOfWork unitOfWork, TimeProvider clock, CancellationToken cancellationToken)
    {
        ModeloDeDocumento? modelo = await modeloDeDocumentoRepository
            .ObterPorIdAsync(command.ModeloDeDocumentoId, cancellationToken)
            .ConfigureAwait(false);
        if (modelo is null || modelo.ProcessoSeletivoId != command.ProcessoSeletivoId)
        {
            return Result<ModeloDeDocumentoDto>.Failure(new DomainError(
                ModeloDeDocumentoErrorCodes.NaoEncontrado, "Modelo de documento não encontrado neste Processo Seletivo."));
        }

        return await ConfirmarEGravarAsync(modelo, modeloDeDocumentoRepository, storage, unitOfWork, clock, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ModeloDeDocumentoDto>> ConfirmarEGravarAsync(
        ModeloDeDocumento modelo, IModeloDeDocumentoRepository modeloDeDocumentoRepository,
        IArquivoArmazenadoStorage storage, IUnitOfWork unitOfWork, TimeProvider clock, CancellationToken cancellationToken)
    {
        Result confirmacao = await ConfirmacaoDoArquivoEnviado
            .ConfirmarAsync(modelo, ModeloDeDocumento.TamanhoMaximoBytes, Recusas, modeloDeDocumentoRepository, storage, clock, cancellationToken)
            .ConfigureAwait(false);
        if (confirmacao.IsFailure)
        {
            return Result<ModeloDeDocumentoDto>.Failure(confirmacao.Error!);
        }

        modeloDeDocumentoRepository.Atualizar(modelo);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Result<ModeloDeDocumentoDto>.Success(ModeloDeDocumentoMapping.ToDto(modelo));
    }
}
