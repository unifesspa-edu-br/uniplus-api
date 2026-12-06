namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using System.Security.Cryptography;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public static class ConfirmarEnvioDeArquivoDoModeloCommandHandler
{
    public static async Task<(Result<ArquivoDoModeloDto> Resposta, IEnumerable<object> Eventos)> Handle(ConfirmarEnvioDeArquivoDoModeloCommand command,
        IModeloDeDocumentoRepository repository, IArquivoArmazenadoStorage storage, IUnitOfWork unitOfWork,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(clock);
        ModeloDeDocumento? modelo = await repository.ObterPorIdAsync(command.ModeloId, cancellationToken).ConfigureAwait(false);
        if (modelo is null) return (Result<ArquivoDoModeloDto>.Failure(RecusasDoModeloDeDocumento.NaoEncontrado), []);
        ArquivoDoModeloDeDocumento? arquivo = modelo.Arquivos.FirstOrDefault(a => a.Id == command.ArquivoId);
        if (arquivo is null) return (Result<ArquivoDoModeloDto>.Failure(RecusasDoModeloDeDocumento.ArquivoNaoEncontrado), []);
        Result<Unifesspa.UniPlus.ArquivosEnviados.IArquivoEnviado> preparado = modelo.PrepararConfirmacao(arquivo);
        if (preparado.IsFailure) return (Result<ArquivoDoModeloDto>.Failure(preparado.Error!), []);
        Result<ArquivoDoModeloDto> resultado = await ConfirmarAsync(modelo, arquivo, storage, unitOfWork, clock, cancellationToken).ConfigureAwait(false);
        return (resultado, resultado.IsSuccess ? modelo.DequeueDomainEvents().Cast<object>() : []);
    }

    private static async Task<Result<ArquivoDoModeloDto>> ConfirmarAsync(ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo,
        IArquivoArmazenadoStorage storage, IUnitOfWork unitOfWork, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArquivoEnviadoLido lido = await LeituraDoArquivoEnviado.LerAsync(storage, arquivo.ObjectKey, ArquivoDoModeloDeDocumento.TamanhoMaximoBytes, cancellationToken).ConfigureAwait(false);
        Result validacao = Validar(arquivo, lido);
        if (validacao.IsFailure) return Result<ArquivoDoModeloDto>.Failure(validacao.Error!);
        Result confirmado = modelo.RegistrarConfirmacao(arquivo, lido.Conteudo.LongLength, Convert.ToHexStringLower(SHA256.HashData(lido.Conteudo)), clock);
        if (confirmado.IsFailure) return Result<ArquivoDoModeloDto>.Failure(confirmado.Error!);
        await storage.SalvarConteudoSeladoAsync(arquivo.ObjectKeyConfirmado!, lido.Conteudo, arquivo.TipoDeMidia, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<ArquivoDoModeloDto>.Success(ModeloDeDocumentoMapping.Arquivo(arquivo));
    }

    private static Result Validar(ArquivoDoModeloDeDocumento arquivo, ArquivoEnviadoLido lido) => lido.Situacao switch
    {
        SituacaoDoArquivoEnviado.Ausente => Result.Failure(new(ModeloDeDocumentoDoCadastroErrorCodes.ObjetoNaoEncontrado, "O arquivo não foi enviado ao armazenamento ou o prazo de envio terminou. Inicie o envio de novo.")),
        SituacaoDoArquivoEnviado.Excedido => Result.Failure(new(ModeloDeDocumentoDoCadastroErrorCodes.TamanhoExcedido, "O arquivo passa de 10 MB.")),
        _ => arquivo.ValidarConteudo(lido.Conteudo.LongLength, lido.ContentType, lido.Conteudo),
    };
}
