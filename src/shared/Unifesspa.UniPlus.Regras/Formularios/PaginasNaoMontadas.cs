namespace Unifesspa.UniPlus.Regras.Formularios;

/// <summary>Páginas recusadas e os códigos que ainda podem identificar suas seções.</summary>
public sealed class PaginasNaoMontadas
{
    public PaginasNaoMontadas(IEnumerable<string> codigos, bool haPaginaSemCodigoConhecido)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        Codigos = new HashSet<string>(codigos, StringComparer.Ordinal);
        HaPaginaSemCodigoConhecido = haPaginaSemCodigoConhecido;
    }

    /// <summary>Reúne os códigos conhecidos e identifica páginas sem código reconhecido.</summary>
    public static PaginasNaoMontadas DasPaginas(IEnumerable<string?> codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        string?[] enviados = [.. codigos];
        return new(enviados.OfType<string>(), enviados.Any(static c => c is null));
    }

    /// <summary>O pedido veio sem a lista de páginas; a conferência da seção de todo item fica adiada.</summary>
    public static PaginasNaoMontadas SemListaDePaginas { get; } = new([], true);

    public static PaginasNaoMontadas Nenhuma { get; } = new([], false);
    public IReadOnlySet<string> Codigos { get; }
    public bool HaPaginaSemCodigoConhecido { get; }
    public bool AdiaASecao(string paginaCodigo) => HaPaginaSemCodigoConhecido || Codigos.Contains(paginaCodigo);
}
