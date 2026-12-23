namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Services.Inscricoes;

/// <summary>Carrega os documentos enviados para a avaliação da inscrição.</summary>
public sealed class DocumentosEnviadosDaInscricao(
    IDocumentoDaInscricaoRepository repositorio, ICorrecaoPendenteRepository correcoes,
    PermissaoParaAlterarArquivosResolver permissoes)
{
    public async Task<ArquivosDaInscricao> CarregarAsync(Guid inscricaoId, CorrecoesDaInscricao? pendentes, CancellationToken cancellationToken)
    {
        IReadOnlyList<ApresentacaoDeDocumento> enviados = await repositorio.ListarApresentacoesDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ApresentacaoDaCorrecaoPendente> documentos = await repositorio.ListarDocumentosDaCorrecaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IEnumerable<IDocumentoDaInscricao> abrangidos = enviados.Cast<IDocumentoDaInscricao>()
            .Concat(documentos.Where(d => pendentes?.Todas.Any(c => c.Id == d.CorrecaoPendenteId) == true));
        return await CarregarArquivosAsync(inscricaoId, abrangidos, pendentes, null, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ArquivosDaInscricao> CarregarParaOCandidatoAsync(
        Inscricao inscricao, CorrecoesDaInscricao? pendentes, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        pendentes ??= await correcoes.ObterDaInscricaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false);
        PermissaoParaAlterarArquivos permissao = await permissoes.ResolverAsync(inscricao, pendentes, agora, cancellationToken).ConfigureAwait(false);
        return await CarregarDoCandidatoAsync(inscricao.Id, pendentes, permissao, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Os documentos enviados nas convocações da inscrição, com o que a permissão do formulário pedido admite. O que se mudou
    /// depois do envio só entra pelas correções informadas, que são as da convocação pedida.
    /// </summary>
    public async Task<ArquivosDaInscricao> CarregarDaConvocacaoAsync(
        Guid inscricaoId, CorrecoesDaInscricao pendentes, IPermissaoParaAlterarArquivos permissao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pendentes);
        IEnumerable<IDocumentoDaInscricao> abrangidos = await DasConvocacoesAsync(inscricaoId, pendentes, cancellationToken).ConfigureAwait(false);
        return await CarregarArquivosAsync(inscricaoId, abrangidos, pendentes, permissao, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Os formulários com arquivo acrescentado ou retirado depois do envio, nas correções de uma convocação.</summary>
    public async Task<IReadOnlySet<string>> FormulariosComArquivoAlteradoAsync(
        Guid inscricaoId, CorrecoesDaInscricao pendentes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pendentes);
        if (pendentes.Todas.Count == 0) return new HashSet<string>(StringComparer.Ordinal);
        IEnumerable<IDocumentoDaInscricao> abrangidos = await DasConvocacoesAsync(inscricaoId, pendentes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> formularios = await repositorio.ListarFormulariosDosPreenchimentosAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        ArquivosDaInscricao arquivos = await MontarAsync(inscricaoId, abrangidos, pendentes, formularios, null, cancellationToken).ConfigureAwait(false);
        return arquivos.FormulariosComArquivoAlterado();
    }

    // Os documentos em correção que entram são só os das correções informadas.
    private async Task<IEnumerable<IDocumentoDaInscricao>> DasConvocacoesAsync(
        Guid inscricaoId, CorrecoesDaInscricao pendentes, CancellationToken cancellationToken)
    {
        IReadOnlyList<IDocumentoDaInscricao> documentos = await repositorio.ListarDocumentosDasConvocacoesAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        HashSet<Guid> lidas = [.. pendentes.Todas.Select(static correcao => correcao.Id)];
        return documentos.Where(d => d is not ApresentacaoDaCorrecaoPendente emCorrecao || lidas.Contains(emCorrecao.CorrecaoPendenteId));
    }

    public async Task<string?> NomeParaDownloadAsync(Guid inscricaoId, Guid arquivoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<IDocumentoDaInscricao> deConvocacao = await repositorio.ListarDocumentosDasConvocacoesAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<IDocumentoDaInscricao> daInscricao = await ListarDoCandidatoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        ArquivosDaInscricao arquivos = await CarregarArquivosAsync(inscricaoId, daInscricao.Concat(deConvocacao), null, null, cancellationToken).ConfigureAwait(false);
        return arquivos.NomeParaDownload(arquivoId);
    }

    private async Task<ArquivosDaInscricao> CarregarDoCandidatoAsync(Guid inscricaoId, CorrecoesDaInscricao? pendentes,
        PermissaoParaAlterarArquivos? permissao, CancellationToken cancellationToken)
    {
        IReadOnlyList<IDocumentoDaInscricao> documentos = await ListarDoCandidatoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return await CarregarArquivosAsync(inscricaoId, documentos, pendentes, permissao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<IDocumentoDaInscricao>> ListarDoCandidatoAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ApresentacaoDeDocumento> enviados = await repositorio.ListarApresentacoesDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ApresentacaoDaCorrecaoPendente> documentos = await repositorio.ListarDocumentosDaCorrecaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return [.. enviados, .. documentos];
    }

    private async Task<ArquivosDaInscricao> CarregarArquivosAsync(Guid inscricaoId, IEnumerable<IDocumentoDaInscricao> documentos,
        CorrecoesDaInscricao? pendentes, IPermissaoParaAlterarArquivos? permissao, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, string> formularios = permissao is null ? new Dictionary<Guid, string>()
            : await repositorio.ListarFormulariosDosPreenchimentosAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return await MontarAsync(inscricaoId, documentos, pendentes, formularios, permissao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ArquivosDaInscricao> MontarAsync(Guid inscricaoId, IEnumerable<IDocumentoDaInscricao> documentos,
        CorrecoesDaInscricao? pendentes, IReadOnlyDictionary<Guid, string> formularios, IPermissaoParaAlterarArquivos? permissao,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, IDocumentoDaInscricao> apresentacoes = documentos.ToDictionary(static documento => documento.Id);
        ArquivoDaApresentacao[] arquivos = [.. (await repositorio.ListarArquivosDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false))
            .Where(a => (a.ApresentacaoId ?? a.ApresentacaoDaCorrecaoPendenteId) is { } id && apresentacoes.ContainsKey(id))];
        return ArquivosDaInscricao.Criar(apresentacoes, arquivos, pendentes, formularios, permissao);
    }
}
