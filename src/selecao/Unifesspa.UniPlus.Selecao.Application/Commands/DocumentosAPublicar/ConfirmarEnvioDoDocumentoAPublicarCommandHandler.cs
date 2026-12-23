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
        ConfirmarEnvioDoDocumentoAPublicarCommand command, BloqueioDoProcessoSeletivo bloqueio,
        AlcanceDosDocumentosAPublicar alcances, IDocumentoAPublicarRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(bloqueio);
        ArgumentNullException.ThrowIfNull(alcances);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        if (!await bloqueio.BloquearCompartilhadoSeExisteAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false))
            return (Result<DocumentoAPublicarDto>.Failure(AcessoAoProcesso.NaoEncontrado()), []);
        Result<AlcanceDaRota> alcance = await alcances.ParaAlterarAsync(command.ProcessoSeletivoId, command.FaseId, cancellationToken).ConfigureAwait(false);
        return alcance.IsFailure
            ? (Result<DocumentoAPublicarDto>.Failure(alcance.Error!), [])
            : await EnviarParaVerificacaoAsync(command, alcance.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<DocumentoAPublicarDto>, IEnumerable<object>)> EnviarParaVerificacaoAsync(
        ConfirmarEnvioDoDocumentoAPublicarCommand command, AlcanceDaRota alcance, IDocumentoAPublicarRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        DocumentoAPublicar? documento = await repository.ObterParaMutacaoAsync(command.DocumentoAPublicarId, cancellationToken).ConfigureAwait(false);
        Result<DocumentoAPublicar> conferencia = alcance.Conferir(documento);
        if (conferencia.IsFailure) return (Result<DocumentoAPublicarDto>.Failure(conferencia.Error!), []);
        Result resultado = conferencia.Value!.EnviarParaVerificacao(command.ETag);
        if (resultado.IsFailure) return (Result<DocumentoAPublicarDto>.ValidationFailure(resultado.Errors), []);
        return await GravarAsync(conferencia.Value!, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<DocumentoAPublicarDto>, IEnumerable<object>)> GravarAsync(
        DocumentoAPublicar documento, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return (Result<DocumentoAPublicarDto>.Success(DocumentoAPublicarMapping.ToDto(documento)),
            [PedidoDeVerificacaoDoArquivoEnviado.De(documento, DestinoDoResultado.DocumentosAPublicar), new ConferirVerificacaoDoDocumentoAPublicar(documento.Id)]);
    }
}
