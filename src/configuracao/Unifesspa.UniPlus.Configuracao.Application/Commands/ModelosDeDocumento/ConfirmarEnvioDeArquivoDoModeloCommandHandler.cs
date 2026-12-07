namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Verificador.Contratos;

public static class ConfirmarEnvioDeArquivoDoModeloCommandHandler
{
    public static async Task<(Result<ArquivoDoModeloDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        ConfirmarEnvioDeArquivoDoModeloCommand command, IModeloDeDocumentoRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ModeloDeDocumento? modelo = await repository.ObterPorIdAsync(command.ModeloId, cancellationToken).ConfigureAwait(false);
        if (modelo is null) return (Result<ArquivoDoModeloDto>.Failure(RecusasDoModeloDeDocumento.NaoEncontrado), []);
        ArquivoDoModeloDeDocumento? arquivo = modelo.Arquivos.FirstOrDefault(a => a.Id == command.ArquivoId);
        if (arquivo is null) return (Result<ArquivoDoModeloDto>.Failure(RecusasDoModeloDeDocumento.ArquivoNaoEncontrado), []);
        Result resultado = modelo.EnviarParaVerificacao(arquivo, command.ETag);
        if (resultado.IsFailure) return (Result<ArquivoDoModeloDto>.ValidationFailure(resultado.Errors), []);
        return await GravarAsync(arquivo, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<ArquivoDoModeloDto>, IEnumerable<object>)> GravarAsync(
        ArquivoDoModeloDeDocumento arquivo, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return (Result<ArquivoDoModeloDto>.Success(ModeloDeDocumentoMapping.Arquivo(arquivo)),
                [PedidoDeVerificacaoDoArquivoEnviado.De(arquivo, DestinoDoResultado.Configuracao), new ConferirVerificacaoDoArquivoDoModelo(arquivo.Id)]);
        }
        catch (Exception ex) when (ConstraintVioladaNaGravacao.NomeDaConstraintViolada(ex) == RestricoesDoBanco.ArquivoDoModeloFormatoOcupado)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return (Result<ArquivoDoModeloDto>.Failure(new(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo, "Já existe arquivo neste formato confirmado ou em verificação.")), []);
        }
    }
}
