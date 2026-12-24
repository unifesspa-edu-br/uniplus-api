namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Interfaces;

/// <summary>A busca de um arquivo pelas rotas e consultas da inscrição.</summary>
internal static class LeituraDoArquivoDaInscricao
{
    /// <summary>
    /// O arquivo, ou nulo quando não existe ou é de documento de recurso, que não faz parte da inscrição. O arquivo
    /// ligado a um documento não repete o recurso, e por isso o documento é consultado.
    /// </summary>
    public static async Task<ArquivoDaApresentacao?> ObterArquivoDaInscricaoAsync(
        this IDocumentoDaInscricaoRepository documentos, Guid arquivoId, CancellationToken cancellationToken)
    {
        ArquivoDaApresentacao? arquivo = await documentos.ObterArquivoAsync(arquivoId, cancellationToken).ConfigureAwait(false);
        if (arquivo is null || arquivo.RecursoId is not null) return null;
        if (arquivo.ApresentacaoId is not { } documentoId) return arquivo;
        ApresentacaoDeDocumento? documento = await documentos.ObterApresentacaoAsync(documentoId, cancellationToken).ConfigureAwait(false);
        return documento?.RecursoId is null ? arquivo : null;
    }
}
