namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Kernel.Results;

internal sealed class UnicidadeDaColeta(
    IReadOnlySet<string> conhecidosAntes, IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes)
{
    private readonly HashSet<int> _ordens = [];
    private readonly HashSet<int> _ordensRepetidas = [];
    private readonly HashSet<(string Grupo, int Ordem)> _ordensRepetidasDosGrupos = [];
    private readonly HashSet<string> _codigosDeGrupo = new(StringComparer.Ordinal);
    private readonly List<FieldError> _recusas = [];
    internal Dictionary<string, ItemDoGrafo> Dados { get; } = new(StringComparer.Ordinal);

    internal IReadOnlyList<FieldError> Conferir(IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo> grupos)
    {
        foreach (ItemDoGrafo item in itens) ConferirItem(item);
        foreach (GrupoDoGrafo grupo in grupos) ConferirGrupo(grupo);
        return _recusas;
    }

    private void ConferirItem(ItemDoGrafo item)
    {
        if (!Dados.TryAdd(item.DadoCodigo, item)) RecusarCodigoRepetido(item.DadoCodigo);
        if (!_ordens.Add(item.Ordem) && _ordensRepetidas.Add(item.Ordem)) _recusas.Add(new(null, OrdemDuplicada(item.Ordem)));
    }

    private void ConferirGrupo(GrupoDoGrafo grupo)
    {
        bool novo = _codigosDeGrupo.Add(grupo.Codigo);
        if (Dados.ContainsKey(grupo.Codigo) || derivacoes.ContainsKey(grupo.Codigo)
            || conhecidosAntes.Contains(grupo.Codigo) || !novo) RecusarCodigoRepetido(grupo.Codigo);
        if (!_ordens.Add(grupo.Ordem) && _ordensRepetidas.Add(grupo.Ordem)) _recusas.Add(new(null, OrdemDuplicada(grupo.Ordem)));
        HashSet<int> ordens = [];
        foreach (ItemDoGrafo subitem in grupo.Subitens) ConferirSubitem(grupo, subitem, ordens);
    }

    private void ConferirSubitem(GrupoDoGrafo grupo, ItemDoGrafo subitem, HashSet<int> ordens)
    {
        bool novo = Dados.TryAdd(subitem.DadoCodigo, subitem);
        if (_codigosDeGrupo.Contains(subitem.DadoCodigo) || derivacoes.ContainsKey(subitem.DadoCodigo) || !novo)
            RecusarCodigoRepetido(subitem.DadoCodigo);
        string descricao = DescricaoDoGrupo(grupo.Codigo);
        if (!ordens.Add(subitem.Ordem) && _ordensRepetidasDosGrupos.Add((descricao, subitem.Ordem))) _recusas.Add(new(null, new DomainError(GrafoFormularioErrorCodes.OrdemDuplicada,
            $"A ordem {subitem.Ordem} é usada por mais de um campo {descricao} — altere a ordem para que cada campo tenha uma posição diferente.")));
    }

    private static string DescricaoDoGrupo(string codigo) => FormaDoGrupo.CodigoTemFormaValida(codigo)
        ? $"do grupo '{codigo}'" : "em um grupo";

    private void RecusarCodigoRepetido(string codigo) => _recusas.Add(new(null, DadoDuplicado(codigo), Origem: codigo));

    private static DomainError DadoDuplicado(string codigo) =>
        new(GrafoFormularioErrorCodes.DadoDuplicado, $"O código '{codigo}' aparece mais de uma vez no formulário, entre dados e grupos.");

    private static DomainError OrdemDuplicada(int ordem) =>
        new(GrafoFormularioErrorCodes.OrdemDuplicada, $"A ordem {ordem} é usada por mais de um item ou grupo — altere a ordem para que cada item ou grupo tenha uma posição diferente.");
}
