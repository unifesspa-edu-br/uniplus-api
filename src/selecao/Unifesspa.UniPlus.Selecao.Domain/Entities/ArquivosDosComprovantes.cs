namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using ValueObjects;

/// <summary>
/// Os arquivos que constam de um ou mais comprovantes da inscrição. O comprovante identifica o arquivo pela exigência, pela pessoa e
/// pelo SHA-256 do conteúdo.
/// </summary>
public sealed class ArquivosDosComprovantes(IEnumerable<DocumentoDoComprovante> documentos)
{
    private readonly HashSet<(Guid ExigenciaId, string? MembroId, string HashSha256)> _arquivos =
        [.. documentos.SelectMany(static documento => documento.Arquivos.Select(
            arquivo => (documento.ExigenciaId, documento.OcorrenciaId, arquivo.HashSha256)))];

    /// <summary>Se o arquivo consta como apresentação do documento. O que ainda não tem SHA-256 não consta.</summary>
    public bool Contem(ApresentacaoDeDocumento documento, ArquivoDaApresentacao arquivo)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(arquivo);
        return arquivo.HashSha256 is { } hash && _arquivos.Contains((documento.ExigenciaId, documento.MembroId, hash));
    }
}
