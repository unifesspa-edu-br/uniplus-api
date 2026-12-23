namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

public sealed class DescarteDaCorrecaoPendente(
    IInscricaoRepository inscricoes, ICorrecaoPendenteRepository repositorio,
    IDocumentoDaInscricaoRepository documentos, IArquivosAApagarRepository arquivosAApagar, TimeProvider relogio)
{
    public async Task<Result> DescartarAsync(Inscricao inscricao, CorrecoesDaInscricao correcoes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(correcoes);
        if (correcoes.Todas.Count == 0)
            return Result.Failure(new DomainError(InscricaoErrorCodes.CorrecaoPendenteNaoEncontrada,
                "Você não tem correção pendente nesta inscrição. Só é possível descartar uma correção que foi começada e ainda não foi enviada."));
        if (!await inscricoes.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, false, cancellationToken).ConfigureAwait(false))
            return Result.Failure(AcessoAoDocumentoDaInscricao.InscricaoAlterada);
        await AgendarLimpezaAsync(inscricao.Id, correcoes, cancellationToken).ConfigureAwait(false);
        foreach (CorrecaoPendente correcao in correcoes.Todas)
            await repositorio.RemoverAsync(correcao, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task AgendarLimpezaAsync(Guid inscricaoId, CorrecoesDaInscricao correcoes, CancellationToken cancellationToken)
    {
        IReadOnlyList<ApresentacaoDaCorrecaoPendente> apresentacoes = await documentos.ListarDocumentosPorCorrecoesAsync(correcoes, cancellationToken).ConfigureAwait(false);
        HashSet<Guid> ids = apresentacoes.Select(static apresentacao => apresentacao.Id).ToHashSet();
        IReadOnlyList<ArquivoDaApresentacao> arquivos = await documentos.ListarArquivosDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        foreach (ArquivoDaApresentacao arquivo in arquivos.Where(a => a.ApresentacaoDaCorrecaoPendenteId is { } id && ids.Contains(id)))
            await AgendaDeLimpezaDoArquivoDoCandidato.AgendarAsync(arquivosAApagar, arquivo, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }
}
