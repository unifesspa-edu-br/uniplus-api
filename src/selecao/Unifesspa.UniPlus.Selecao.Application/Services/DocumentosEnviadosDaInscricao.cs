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
        CorrecoesDaInscricao? pendentes = await correcoes.ObterDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return await CarregarAsync(inscricaoId, pendentes, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ArquivosDaInscricao> CarregarAsync(Guid inscricaoId, CorrecoesDaInscricao? pendentes, CancellationToken cancellationToken)
    {
        IReadOnlyList<ApresentacaoDeDocumento> documentos = await repositorio
            .ListarApresentacoesDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return await CarregarArquivosAsync(inscricaoId, documentos, pendentes, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ArquivosDaInscricao> CarregarParaOCandidatoAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        CorrecoesDaInscricao? pendentes = await correcoes.ObterDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return await CarregarParaOCandidatoAsync(inscricaoId, pendentes, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ArquivosDaInscricao> CarregarParaOCandidatoAsync(Guid inscricaoId, CorrecoesDaInscricao? pendentes, CancellationToken cancellationToken)
    {
        IReadOnlyList<ApresentacaoDeDocumento> enviados = await repositorio
            .ListarApresentacoesDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ApresentacaoDaCorrecaoPendente> correcoes = await repositorio
            .ListarDocumentosDaCorrecaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return await CarregarArquivosAsync(inscricaoId, enviados.Cast<IDocumentoDaInscricao>().Concat(correcoes), pendentes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ArquivosDaInscricao> CarregarArquivosAsync(
        Guid inscricaoId, IEnumerable<IDocumentoDaInscricao> documentos, CorrecoesDaInscricao? pendentes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, IDocumentoDaInscricao> apresentacoes = documentos.ToDictionary(static documento => documento.Id);
        ArquivoDaApresentacao[] arquivos = [.. (await repositorio
            .ListarArquivosDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false))
            .Where(a => (a.ApresentacaoId ?? a.ApresentacaoDaCorrecaoPendenteId) is { } id && apresentacoes.ContainsKey(id))];
        IEnumerable<Guid> retirados = pendentes?.Todas.SelectMany(static correcao => correcao.ArquivosRetirados) ?? [];
        return ArquivosDaInscricao.Criar(apresentacoes, arquivos, retirados);
    }
}
