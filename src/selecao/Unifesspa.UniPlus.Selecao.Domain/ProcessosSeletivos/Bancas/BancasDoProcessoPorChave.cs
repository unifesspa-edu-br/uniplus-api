namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// As identidades das bancas que o processo declara agora, achadas pela chave local. A chave é única no processo; é por ela que
/// cada citação editável a banca encontra a identidade, quando a banca existe.
/// </summary>
internal sealed record BancasDoProcessoPorChave
{
    private readonly Dictionary<string, Guid> _identidades;

    internal BancasDoProcessoPorChave(IEnumerable<IdentidadeDaBanca> declaradas)
    {
        ArgumentNullException.ThrowIfNull(declaradas);

        _identidades = [];
        foreach (IdentidadeDaBanca identidade in declaradas)
        {
            _identidades.TryAdd(identidade.Chave.Valor, identidade.Id);
        }
    }

    /// <summary>A identidade da banca de chave exata, ou nulo quando a chave não é citada ou nenhuma banca a declara.</summary>
    internal Guid? IdDa(string? chave) =>
        chave is not null && _identidades.TryGetValue(chave, out Guid id) ? id : null;
}
