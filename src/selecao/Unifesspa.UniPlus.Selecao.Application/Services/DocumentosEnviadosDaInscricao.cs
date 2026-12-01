namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

/// <summary>
/// Carrega os documentos enviados para a avaliação da inscrição.
/// </summary>
public sealed class DocumentosEnviadosDaInscricao(IDocumentoDaInscricaoRepository repositorio)
{
    public async Task<ArquivosDaInscricao> CarregarAsync(
        Guid inscricaoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repositorio);

        Dictionary<Guid, ApresentacaoDeDocumento> apresentacoes = (await repositorio
            .ListarApresentacoesDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false)).ToDictionary(static a => a.Id);
        ArquivoDaApresentacao[] arquivos = [.. (await repositorio
            .ListarArquivosDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false))
            .Where(a => a.ApresentacaoId is { } id && apresentacoes.ContainsKey(id))];
        return ArquivosDaInscricao.Criar(apresentacoes, arquivos);
    }

}
