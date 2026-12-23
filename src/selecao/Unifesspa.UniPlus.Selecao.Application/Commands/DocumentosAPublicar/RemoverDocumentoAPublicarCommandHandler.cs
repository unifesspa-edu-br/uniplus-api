namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class RemoverDocumentoAPublicarCommandHandler
{
    public static async Task<(Result Resposta, IEnumerable<object> Mensagens)> Handle(
        RemoverDocumentoAPublicarCommand command, BloqueioDoProcessoSeletivo bloqueio,
        AlcanceDosDocumentosAPublicar alcances, IDocumentoAPublicarRepository documentos,
        IAtoDoProcessoRepository atos, IUnitOfWork unidadeDeTrabalho, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(bloqueio);
        ArgumentNullException.ThrowIfNull(alcances);
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(atos);
        ArgumentNullException.ThrowIfNull(unidadeDeTrabalho);
        await bloqueio.BloquearExclusivoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<AlcanceDaRota> alcance = await alcances.ParaAlterarAsync(command.ProcessoSeletivoId, command.FaseId, cancellationToken).ConfigureAwait(false);
        if (alcance.IsFailure) return (Result.Failure(alcance.Error!), []);
        DocumentoAPublicar? documento = await documentos.ObterParaMutacaoAsync(command.DocumentoAPublicarId, cancellationToken).ConfigureAwait(false);
        Result<DocumentoAPublicar> conferencia = alcance.Value!.Conferir(documento);
        if (conferencia.IsFailure) return (Result.Failure(conferencia.Error!), []);
        return await RemoverSeNaoPublicadoAsync(conferencia.Value!, documentos, atos, unidadeDeTrabalho, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result Resposta, IEnumerable<object> Mensagens)> RemoverSeNaoPublicadoAsync(
        DocumentoAPublicar documento, IDocumentoAPublicarRepository documentos, IAtoDoProcessoRepository atos,
        IUnitOfWork unidadeDeTrabalho, CancellationToken cancellationToken)
    {
        IReadOnlySet<Guid> usados = await atos.ListarDocumentosJaUsadosAsync(documento.ProcessoSeletivoId, [documento.Id], cancellationToken).ConfigureAwait(false);
        if (usados.Contains(documento.Id))
            return (Result.Failure(new(DocumentoAPublicarErrorCodes.Publicado, MensagensDoDocumentoAPublicar.Publicado)), []);
        documentos.Remover(documento);
        await unidadeDeTrabalho.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        string? chave = documento.ChaveDefinitivaARemover;
        return (Result.Success(), chave is null ? [] : [new RemoverArquivosDosDocumentosRemovidos([chave])]);
    }
}
