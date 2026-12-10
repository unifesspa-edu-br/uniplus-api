namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>As exigências gravadas e as conhecidas por versões publicadas do processo.</summary>
public sealed record ExigenciasConhecidasPelaChave(
    IReadOnlyDictionary<string, DocumentoExigido> Gravadas, IReadOnlyDictionary<string, Guid> Publicadas)
{
    /// <summary>Não há exigências conhecidas antes da primeira publicação.</summary>
    public static ExigenciasConhecidasPelaChave Nenhuma { get; } = new(
        new Dictionary<string, DocumentoExigido>(StringComparer.Ordinal), new Dictionary<string, Guid>(StringComparer.Ordinal));

    internal (DocumentoExigido? Gravada, Guid? IdPublicado) Reconhecer(string? chave) =>
        chave is null ? (null, null) : Gravadas.TryGetValue(chave, out DocumentoExigido? gravada) ? (gravada, gravada.Id)
        : Publicadas.TryGetValue(chave, out Guid publicada) ? (null, publicada) : (null, null);
}
