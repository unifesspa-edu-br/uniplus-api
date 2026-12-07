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

    public static PaginasNaoMontadas Nenhuma { get; } = new([], false);
    public IReadOnlySet<string> Codigos { get; }
    public bool HaPaginaSemCodigoConhecido { get; }
    public bool AdiaASecao(string paginaCodigo) => HaPaginaSemCodigoConhecido || Codigos.Contains(paginaCodigo);
}
