namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Lê os arquivos que a pessoa enviou num prazo de recurso; quem ainda não enviou nenhum recebe o conjunto vazio.</summary>
internal static class LeituraDosArquivosDoPrazo
{
    internal static async Task<ArquivosDoRecurso> ListarArquivosDoPrazoAsync(
        this IDocumentosDoRecurso documentos, Guid inscricaoId, Guid prazoDeRecursoId, CancellationToken cancellationToken) =>
        await documentos.ObterPreenchimentoAsync(inscricaoId, prazoDeRecursoId, cancellationToken).ConfigureAwait(false) is { } preenchimento
            ? await documentos.ListarArquivosAsync(preenchimento, cancellationToken).ConfigureAwait(false)
            : new ArquivosDoRecurso([], []);
}
