namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

/// <summary>
/// Carrega os documentos enviados para a avaliação da inscrição.
/// </summary>
public sealed class DocumentosEnviadosDaInscricao(IDocumentoDaInscricaoRepository repositorio, ICorrecaoPendenteRepository correcoes)
{
    public async Task<ArquivosDaInscricao> CarregarAsync(
        Guid inscricaoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repositorio);

        IReadOnlyList<ApresentacaoDeDocumento> documentos = await repositorio
            .ListarApresentacoesDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return await CarregarArquivosAsync(inscricaoId, documentos, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ArquivosDaInscricao> CarregarParaOCandidatoAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repositorio);
        IReadOnlyList<ApresentacaoDeDocumento> enviados = await repositorio
            .ListarApresentacoesDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ApresentacaoDaCorrecaoPendente> correcoes = await repositorio
            .ListarDocumentosDaCorrecaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return await CarregarArquivosAsync(inscricaoId, enviados.Cast<IDocumentoDaInscricao>().Concat(correcoes), cancellationToken).ConfigureAwait(false);
    }

    private async Task<ArquivosDaInscricao> CarregarArquivosAsync(
        Guid inscricaoId, IEnumerable<IDocumentoDaInscricao> documentos, CancellationToken cancellationToken)
    {
        Dictionary<Guid, IDocumentoDaInscricao> apresentacoes = documentos.ToDictionary(static documento => documento.Id);
        ArquivoDaApresentacao[] arquivos = [.. (await repositorio
            .ListarArquivosDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false))
            .Where(a => (a.ApresentacaoId ?? a.ApresentacaoDaCorrecaoPendenteId) is { } id && apresentacoes.ContainsKey(id))];
        CorrecoesDaInscricao? pendentes = await correcoes.ObterDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IEnumerable<Guid> retirados = pendentes?.Todas.SelectMany(static correcao => correcao.ArquivosRetirados) ?? [];
        return ArquivosDaInscricao.Criar(apresentacoes, arquivos, retirados);
    }
}
