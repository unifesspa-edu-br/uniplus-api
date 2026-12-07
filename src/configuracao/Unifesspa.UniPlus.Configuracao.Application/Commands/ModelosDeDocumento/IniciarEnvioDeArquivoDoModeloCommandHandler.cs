namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public static class IniciarEnvioDeArquivoDoModeloCommandHandler
{
    public static async Task<Result<EnvioDeArquivoDoModeloDto>> Handle(IniciarEnvioDeArquivoDoModeloCommand command,
        IModeloDeDocumentoRepository repository, IArmazenamentoDosArquivosVerificados storage, IUnitOfWork unitOfWork,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(clock);
        ModeloDeDocumento? modelo = await repository.ObterPorIdAsync(command.ModeloId, cancellationToken).ConfigureAwait(false);
        if (modelo is null) return Result<EnvioDeArquivoDoModeloDto>.Failure(RecusasDoModeloDeDocumento.NaoEncontrado);
        Result<ArquivoDoModeloDeDocumento> criado = modelo.IniciarEnvio(command.Formato, command.NomeArquivo, clock, PrazosDoArquivoEnviado.Envio);
        if (criado.IsFailure) return criado.Errors.Count > 0 ? Result<EnvioDeArquivoDoModeloDto>.ValidationFailure(criado.Errors) : Result<EnvioDeArquivoDoModeloDto>.Failure(criado.Error!);
        return await GravarAsync(criado.Value!, repository, storage, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<EnvioDeArquivoDoModeloDto>> GravarAsync(ArquivoDoModeloDeDocumento arquivo,
        IModeloDeDocumentoRepository repository, IArmazenamentoDosArquivosVerificados storage, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        string url = await storage.GerarUrlDeEnvioAsync(arquivo.ObjectKey, arquivo.TipoDeMidia, PrazosDoArquivoEnviado.Envio, cancellationToken).ConfigureAwait(false);
        await repository.AdicionarArquivoAsync(arquivo, cancellationToken).ConfigureAwait(false);
        return await SalvarAsync(arquivo, url, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<EnvioDeArquivoDoModeloDto>> SalvarAsync(ArquivoDoModeloDeDocumento arquivo, string url, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<EnvioDeArquivoDoModeloDto>.Success(new(arquivo.Id, new Uri(url, UriKind.Absolute), arquivo.TipoDeMidia, arquivo.ExpiraEm));
    }
}
