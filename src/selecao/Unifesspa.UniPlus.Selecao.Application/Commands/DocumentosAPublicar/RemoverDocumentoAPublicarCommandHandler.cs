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
        RemoverDocumentoAPublicarCommand command, IRascunhoDeProcessoSeletivoRepository rascunhos,
        IProcessoSeletivoRepository processos, IDocumentoAPublicarRepository documentos,
        IAtoDoProcessoRepository atos, IUnitOfWork unidadeDeTrabalho, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(rascunhos);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(atos);
        ArgumentNullException.ThrowIfNull(unidadeDeTrabalho);
        await rascunhos.ObterParaMutacaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        await processos.TravarAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        DocumentoAPublicar? documento = await documentos.ObterParaMutacaoAsync(command.DocumentoAPublicarId, cancellationToken).ConfigureAwait(false);
        Result<DocumentoAPublicar> conferencia = DocumentoDoProcesso.Conferir(documento, command.ProcessoSeletivoId);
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
