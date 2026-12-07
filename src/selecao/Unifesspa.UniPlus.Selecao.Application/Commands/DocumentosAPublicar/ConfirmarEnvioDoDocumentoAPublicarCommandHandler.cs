namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Mappings;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Verificador.Contratos;

public static class ConfirmarEnvioDoDocumentoAPublicarCommandHandler
{
    public static async Task<(Result<DocumentoAPublicarDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        ConfirmarEnvioDoDocumentoAPublicarCommand command, BloqueioCompartilhadoDoProcessoSeletivo bloqueio,
        IDocumentoAPublicarRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(bloqueio);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        if (!await bloqueio.BloquearSeExisteAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false))
            return (Result<DocumentoAPublicarDto>.Failure(AcessoAoProcesso.NaoEncontrado()), []);
        DocumentoAPublicar? documento = await repository.ObterParaMutacaoAsync(command.DocumentoAPublicarId, cancellationToken).ConfigureAwait(false);
        Result<DocumentoAPublicar> conferencia = DocumentoDoProcesso.Conferir(documento, command.ProcessoSeletivoId);
        if (conferencia.IsFailure) return (Result<DocumentoAPublicarDto>.Failure(conferencia.Error!), []);
        documento = conferencia.Value!;
        Result resultado = documento.EnviarParaVerificacao(command.ETag);
        if (resultado.IsFailure) return (Result<DocumentoAPublicarDto>.ValidationFailure(resultado.Errors), []);
        return await GravarAsync(documento, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<DocumentoAPublicarDto>, IEnumerable<object>)> GravarAsync(
        DocumentoAPublicar documento, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return (Result<DocumentoAPublicarDto>.Success(DocumentoAPublicarMapping.ToDto(documento)),
            [PedidoDeVerificacaoDoArquivoEnviado.De(documento, DestinoDoResultado.DocumentosAPublicar), new ConferirVerificacaoDoDocumentoAPublicar(documento.Id)]);
    }
}
