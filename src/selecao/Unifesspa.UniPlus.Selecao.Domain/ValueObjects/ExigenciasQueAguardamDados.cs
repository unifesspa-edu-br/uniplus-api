namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As exigências que ficam à espera de um dado que só se conhece em fase posterior (UNI-REQ-0077), e para quem: cada espera nomeia a
/// exigência e a pessoa da família cujos dados faltam. A pessoa nula vale para todas, inclusive quando o documento não se repete por
/// pessoa. A exigência que espera não é cobrada como faltante.
/// </summary>
public sealed class ExigenciasQueAguardamDados
{
    // Pessoa nula: a espera vale para todas, ou o documento não se repete por pessoa.
    private readonly HashSet<(Guid ExigenciaId, string? OcorrenciaId)> _esperas;

    private ExigenciasQueAguardamDados(IEnumerable<(Guid, string?)> esperas) => _esperas = [.. esperas];

    /// <summary>Nenhuma exigência à espera.</summary>
    public static ExigenciasQueAguardamDados Nenhuma { get; } = new([]);

    /// <summary>As exigências que esperam o dado para qualquer pessoa, inclusive quando o documento não se repete por pessoa.</summary>
    public static ExigenciasQueAguardamDados DeTodasAsPessoas(IEnumerable<Guid> exigencias) =>
        new(exigencias.Select(static id => (id, (string?)null)));

    internal static ExigenciasQueAguardamDados De(IEnumerable<(Guid, string?)> esperas) => new(esperas);

    /// <summary>Se a exigência espera o dado para a pessoa informada; a espera registrada sem pessoa vale para qualquer uma.</summary>
    internal bool Aguarda(Guid exigenciaId, string? ocorrenciaId) =>
        _esperas.Contains((exigenciaId, null)) || _esperas.Contains((exigenciaId, ocorrenciaId));
}
