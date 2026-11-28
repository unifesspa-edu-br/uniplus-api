namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>
/// A origem das listas da coleta: os formulários, os cálculos dos dados e, em cada formulário adotado, os itens, os grupos, os subitens
/// de cada grupo adotado, as páginas e os termos. A declaração guarda só o que a leitura adotou, na ordem enviada, e a causa de uma
/// conferência que aponta o item pela posição dele na lista deve achar a posição em que veio no documento, que o item recusado antes
/// dele desloca. As listas de dentro se nomeiam pela posição canônica do formulário (<c>formularios[1].itens</c>) e do grupo
/// (<c>formularios[1].grupos[0].subitens</c>).
/// </summary>
internal static class ListasDaColeta
{
    internal static IEnumerable<OrigemNoDocumento> Origens(FormularioLido[] formularios, CalculoLido[] calculos) =>
    [
        .. DaLista(
            PartesRecusadasDaColeta.ListaDosFormularios,
            [.. formularios.Where(static formulario => formulario.Formulario is not null).Select(static formulario => (formulario.Formulario!, formulario.PosicaoNoDocumento))]),
        .. formularios.Where(static formulario => !formulario.Recusado).SelectMany(
            (formulario, canonica) => DoFormulario(formulario, $"{PartesRecusadasDaColeta.ListaDosFormularios}[{canonica}]")),
        .. DaLista(
            PartesRecusadasDaColeta.ListaDosCalculos,
            [.. calculos.Where(static calculo => calculo.Configuracao is not null).Select(static calculo => (calculo.Configuracao!, calculo.PosicaoNoDocumento))]),
    ];

    private static IEnumerable<OrigemNoDocumento> DoFormulario(FormularioLido formulario, string lista) =>
    [
        .. DaLista($"{lista}.itens", [.. formulario.Itens.Where(static item => item.Item is not null).Select(static item => (item.Item!, item.PosicaoNoDocumento))]),
        .. DaLista($"{lista}.paginas", [.. formulario.Paginas.Where(static pagina => pagina.Pagina is not null).Select(static pagina => (pagina.Pagina!, pagina.PosicaoNoDocumento))]),
        .. DaLista($"{lista}.termos", [.. formulario.Termos.Where(static termo => termo.Termo is not null).Select(static termo => (termo.Termo!, termo.PosicaoNoDocumento))]),
        .. DaLista($"{lista}.grupos", [.. formulario.Grupos.Where(static grupo => grupo.Grupo is not null).Select(static grupo => (grupo.Grupo!, grupo.PosicaoNoDocumento))]),
        .. formulario.Grupos.Where(static grupo => grupo.Grupo is not null).SelectMany((grupo, canonica) => DosSubitens(grupo, $"{lista}.grupos[{canonica}].subitens")),
    ];

    private static IEnumerable<OrigemNoDocumento> DosSubitens(GrupoLido grupo, string lista) =>
        DaLista(lista, [.. grupo.Campos.Where(static campo => campo.Item is not null).Select(static campo => (campo.Item!, campo.PosicaoNoDocumento))]);

    private static IEnumerable<OrigemNoDocumento> DaLista<T>(string lista, IReadOnlyList<(T Item, int PosicaoDeOrigem)> adotados)
        where T : class =>
        adotados.Count == 0 ? [] : [OrigemNoDocumento.DaLista(lista, adotados, NaOrdemEnviada, [])];

    private static IOrderedEnumerable<T> NaOrdemEnviada<T>(IEnumerable<T> itens) => itens.OrderBy(static _ => 0);
}
