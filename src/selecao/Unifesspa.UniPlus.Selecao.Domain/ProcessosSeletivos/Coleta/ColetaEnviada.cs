namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed record ItemEnviado(string DadoCodigo, int? Ordem, string? PaginaCodigo, Impedimento? Impedimento);
internal sealed record GrupoEnviado(string Codigo, int? Ordem, string? PaginaCodigo, IReadOnlyList<ItemEnviado> Campos);

internal sealed record ColetaEnviada(IReadOnlyList<ItemEnviado> Itens, IReadOnlyList<GrupoEnviado> Grupos, PosicoesEnviadas Posicoes)
{
    internal static ColetaEnviada DosAceitos(IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos, PosicoesEnviadas posicoes) =>
        new([.. dados.Select(DoAceito)], GruposDosAceitos(grupos), posicoes);

    private static ItemEnviado DoAceito(DadoColetado dado) => new(dado.DadoCodigo, dado.Ordem, dado.PaginaCodigo, dado.Impedimento);

    internal static IReadOnlyList<GrupoEnviado> GruposDosAceitos(IEnumerable<GrupoColetado> grupos) =>
        [.. grupos.Select(static grupo => new GrupoEnviado(grupo.Codigo, grupo.Ordem, grupo.PaginaCodigo, [.. grupo.Subitens.Select(DoAceito)]))];

    internal static IReadOnlyList<ItemDoGrafo> ItensParaGrafo(IEnumerable<DadoColetado> dados) =>
        [.. dados.Select(static dado => dado.ParaGrafo())];

    internal static IReadOnlyList<GrupoDoGrafo> GruposParaGrafo(IEnumerable<GrupoColetado> grupos) =>
        [.. grupos.Select(static grupo => grupo.ParaGrafo())];

    internal IReadOnlyList<ItemDoGrafo> ItensComOrdemLida() =>
        [.. Itens.Where(static i => i.Ordem.HasValue && FormaDoItem.CodigoPodeSerRepetidoNaMensagem(i.DadoCodigo)).Select(ParaGrafo)];

    internal IReadOnlyList<GrupoDoGrafo> GruposComOrdemLida() =>
        [.. Grupos.Where(static g => g.Ordem.HasValue && FormaDoGrupo.CodigoTemFormaValida(g.Codigo)).Select(ParaGrafo)];

    internal IReadOnlyList<ItemDoGrafo> TodosOsItensParaGrafo() => [.. Itens.Select(ParaGrafo)];

    internal IReadOnlyList<GrupoDoGrafo> TodosOsGruposParaGrafo() => [.. Grupos.Select(GrupoCompletoParaGrafo)];

    private static ItemDoGrafo ParaGrafo(ItemEnviado item) => new(item.DadoCodigo, item.Ordem ?? 0, item.PaginaCodigo, []);

    private static GrupoDoGrafo GrupoCompletoParaGrafo(GrupoEnviado grupo) => new(grupo.Codigo, grupo.Ordem ?? 0, grupo.PaginaCodigo, [],
        [.. grupo.Campos.Select(ParaGrafo)]);

    private static GrupoDoGrafo ParaGrafo(GrupoEnviado grupo) => new(grupo.Codigo, grupo.Ordem!.Value, grupo.PaginaCodigo, [],
        [.. grupo.Campos.Where(static c => c.Ordem.HasValue && FormaDoItem.CodigoPodeSerRepetidoNaMensagem(c.DadoCodigo)).Select(ParaGrafo)]);

    internal IEnumerable<string> CodigosDosItens() => Itens.Select(static i => i.DadoCodigo)
        .Concat(Grupos.SelectMany(static g => g.Campos.Select(static c => c.DadoCodigo)))
        .Where(FormaDoItem.CodigoPodeSerRepetidoNaMensagem);

    internal IEnumerable<string> CodigosDosGrupos() => Grupos.Select(static g => g.Codigo).Where(FormaDoGrupo.CodigoTemFormaValida);

    internal IReadOnlyList<ItemEstrutura> ParaEstrutura() =>
        [.. Itens.Select(static i => new ItemEstrutura(i.DadoCodigo, i.Ordem, FormaDoItem.CodigoPodeSerRepetidoNaMensagem(i.DadoCodigo) ? i.PaginaCodigo : null)),
         .. Grupos.Select(static g => new ItemEstrutura(g.Codigo, g.Ordem, FormaDoGrupo.CodigoTemFormaValida(g.Codigo) ? g.PaginaCodigo : null))];

    internal IReadOnlyList<Impedimento?> Impedimentos() => [.. Itens.Select(static i => i.Impedimento)];
}
