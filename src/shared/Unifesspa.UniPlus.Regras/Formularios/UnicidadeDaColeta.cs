namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Kernel.Results;

internal sealed class UnicidadeDaColeta(
    IReadOnlySet<string> conhecidosAntes, IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes)
{
    private bool _conferirOrdens = true;
    private readonly HashSet<int> _ordens = [];
    private readonly HashSet<string> _codigosDeGrupo = new(StringComparer.Ordinal);
    internal Dictionary<string, ItemDoGrafo> Dados { get; } = new(StringComparer.Ordinal);

    private DomainError? ConferirItens(IEnumerable<ItemDoGrafo> itens)
    {
        foreach (ItemDoGrafo item in itens)
        {
            if (ConferirItem(item) is { } recusa)
            {
                return recusa;
            }
        }
        return null;
    }

    private DomainError? ConferirItem(ItemDoGrafo item)
    {
        if (!Dados.TryAdd(item.DadoCodigo, item))
        {
            return DadoDuplicado(item.DadoCodigo);
        }
        return !_conferirOrdens || _ordens.Add(item.Ordem) ? null : OrdemDuplicada(item.Ordem);
    }

    private DomainError? ConferirGrupos(IEnumerable<GrupoDoGrafo> grupos)
    {
        foreach (GrupoDoGrafo grupo in grupos)
        {
            if (ConferirGrupo(grupo) is { } recusa)
            {
                return recusa;
            }
        }

        return null;
    }

    private DomainError? ConferirGrupo(GrupoDoGrafo grupo)
    {
        if (Dados.ContainsKey(grupo.Codigo) || derivacoes.ContainsKey(grupo.Codigo)
            || conhecidosAntes.Contains(grupo.Codigo) || !_codigosDeGrupo.Add(grupo.Codigo))
        {
            return DadoDuplicado(grupo.Codigo);
        }

        if (_conferirOrdens && !_ordens.Add(grupo.Ordem))
        {
            return OrdemDuplicada(grupo.Ordem);
        }
        return ConferirSubitens(grupo);
    }

    private DomainError? ConferirSubitens(GrupoDoGrafo grupo)
    {
        HashSet<int> ordens = [];
        foreach (ItemDoGrafo subitem in grupo.Subitens)
        {
            if (ConferirSubitem(grupo, subitem, ordens) is { } recusa)
            {
                return recusa;
            }
        }

        return null;
    }

    private DomainError? ConferirSubitem(GrupoDoGrafo grupo, ItemDoGrafo subitem, HashSet<int> ordens)
    {
        if (_codigosDeGrupo.Contains(subitem.DadoCodigo) || derivacoes.ContainsKey(subitem.DadoCodigo)
            || !Dados.TryAdd(subitem.DadoCodigo, subitem))
        {
            return DadoDuplicado(subitem.DadoCodigo);
        }
        return !_conferirOrdens || ordens.Add(subitem.Ordem) ? null : new DomainError(GrafoFormularioErrorCodes.OrdemDuplicada,
            $"A ordem {subitem.Ordem} é usada por mais de um campo do grupo '{grupo.Codigo}' — a ordem dentro do grupo precisa ser total.");
    }

    internal DomainError? Conferir(IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo> grupos) =>
        ConferirItens(itens) ?? ConferirGrupos(grupos);

    internal DomainError? ConferirCodigos(IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo> grupos)
    {
        _conferirOrdens = false;
        return Conferir(itens, grupos);
    }

    private static DomainError DadoDuplicado(string codigo) =>
        new(GrafoFormularioErrorCodes.DadoDuplicado, $"O código '{codigo}' aparece mais de uma vez no formulário, entre dados e grupos.");

    private static DomainError OrdemDuplicada(int ordem) =>
        new(GrafoFormularioErrorCodes.OrdemDuplicada, $"A ordem {ordem} é usada por mais de um item ou grupo — a ordem de coleta precisa ser total.");
}
