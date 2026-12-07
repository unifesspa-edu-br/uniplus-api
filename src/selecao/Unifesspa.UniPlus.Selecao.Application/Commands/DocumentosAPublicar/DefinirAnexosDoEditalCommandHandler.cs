namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Domain.AnexosDoEdital;
using Domain.Entities;
using Domain.Interfaces;

using Queries.DocumentosAPublicar;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class DefinirAnexosDoEditalCommandHandler
{
    public static async Task<Result<AnexosDoEditalResult>> Handle(DefinirAnexosDoEditalCommand command,
        IRascunhoDeProcessoSeletivoRepository rascunhos, IProcessoSeletivoRepository processos,
        IDocumentoAPublicarRepository documentos, IUnitOfWork unidadeDeTrabalho, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(rascunhos);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(unidadeDeTrabalho);
        DomainError? recusa = await RecusaDoProcessoAsync(command.ProcessoSeletivoId, rascunhos, processos, cancellationToken).ConfigureAwait(false);
        return recusa is not null ? Result<AnexosDoEditalResult>.Failure(recusa)
            : await DefinirAsync(command, documentos, unidadeDeTrabalho, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<AnexosDoEditalResult>> DefinirAsync(DefinirAnexosDoEditalCommand command,
        IDocumentoAPublicarRepository documentos, IUnitOfWork unidadeDeTrabalho, CancellationToken cancellationToken)
    {
        IReadOnlyList<DocumentoAPublicar> anexos = await documentos.ListarAnexosNaoPublicadosAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result resultado = new ListaDeAnexosDoEdital(anexos).DefinirOrdemENomes(command.Anexos);
        if (resultado.IsFailure) return Result<AnexosDoEditalResult>.ValidationFailure(resultado.Errors);
        await unidadeDeTrabalho.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<AnexosDoEditalResult>.Success(AnexosDoEditalResult.DosDocumentos(
            [.. anexos.OrderBy(anexo => anexo.ApresentacaoNoEdital!.Ordem)]));
    }

    private static async Task<DomainError?> RecusaDoProcessoAsync(Guid id, IRascunhoDeProcessoSeletivoRepository rascunhos,
        IProcessoSeletivoRepository processos, CancellationToken cancellationToken)
    {
        if (await rascunhos.ObterParaMutacaoAsync(id, cancellationToken).ConfigureAwait(false) is not null) return null;
        ProcessoSeletivo? processo = await processos.ObterParaMutacaoAsync(id, cancellationToken).ConfigureAwait(false);
        return processo is null ? AcessoAoProcesso.NaoEncontrado() : processo.MutacaoBloqueada();
    }
}
