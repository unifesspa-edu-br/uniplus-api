namespace Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>
/// Leitor entre módulos do cadastro de pessoas que assinam documentos (ADR-0056, ADR-0193). Lê sempre do cadastro vivo,
/// sem cache, porque a autoridade vale no instante da decisão.
/// </summary>
public interface IAssinanteReader
{
    /// <summary>As pessoas ativas com aceite vigente nas unidades indicadas, ordenadas por nome e código.</summary>
    Task<IReadOnlyList<AssinanteView>> ListarAptosDasUnidadesAsync(
        IReadOnlyCollection<Guid> unidadeIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// As pessoas com conta vinculada cujo código está em <paramref name="codigos"/>. Pessoas inativas aparecem;
    /// pessoas removidas e códigos sem cadastro não aparecem.
    /// </summary>
    Task<IReadOnlyList<AssinanteView>> ListarPorCodigosAsync(
        IReadOnlyCollection<string> codigos,
        CancellationToken cancellationToken = default);
}
