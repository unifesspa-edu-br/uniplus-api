namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;

/// <summary>
/// A origem das listas da coleta: os formulários, os cálculos dos dados e, em cada formulário adotado, os itens, os grupos, os subitens
/// de cada grupo adotado, as páginas e os termos. As conferências entregam os formulários e as partes deles na ordem de
/// <see cref="OrdemDaConfiguracao"/> (o formulário pelo código, a parte pela ordem dela), e a causa que aponta a parte pela posição nessa
/// ordem deve achar a posição em que ela veio no documento, que a ordem do autor e a parte recusada antes dela deslocam. As listas de
/// dentro se nomeiam pela mesma posição do formulário (<c>formularios[1].itens</c>) e do grupo (<c>formularios[1].grupos[0].subitens</c>).
/// Os cálculos dos dados ficam na ordem enviada.
/// </summary>
internal static class ListasDaColeta
{
    internal static IEnumerable<OrigemNoDocumento> Origens(FormularioLido[] formularios, CalculoLido[] calculos) =>
    [
        .. DosFormularios(formularios),
        .. DaLista(
            PartesRecusadasDaColeta.ListaDosCalculos,
            [.. calculos.Where(static calculo => calculo.Configuracao is not null).Select(static calculo => (calculo.Configuracao!, calculo.PosicaoNoDocumento))],
            NaOrdemEnviada),
    ];

    /// <summary>Os formulários que a leitura adotou, na ordem em que a configuração os entrega: a posição de cada um nomeia as listas dele.</summary>
    internal static FormularioLido[] AdotadosNaOrdemDaConfiguracao(IEnumerable<FormularioLido> formularios) =>
        NaOrdemDaConfiguracao(
            formularios.Where(static formulario => !formulario.Recusado), static formulario => formulario.Formulario!, OrdemDaConfiguracao.Formularios);

    private static IEnumerable<OrigemNoDocumento> DosFormularios(FormularioLido[] formularios)
    {
        FormularioLido[] adotados = AdotadosNaOrdemDaConfiguracao(formularios);

        return
        [
            .. DaLista(
                PartesRecusadasDaColeta.ListaDosFormularios,
                [.. adotados.Select(static formulario => (formulario.Formulario!, formulario.PosicaoNoDocumento))],
                OrdemDaConfiguracao.Formularios),
            .. adotados.SelectMany((formulario, posicao) => DoFormulario(formulario, $"{PartesRecusadasDaColeta.ListaDosFormularios}[{posicao}]")),
        ];
    }

    private static IEnumerable<OrigemNoDocumento> DoFormulario(FormularioLido formulario, string lista)
    {
        FormularioProcesso[] dono = [formulario.Formulario!];
        GrupoLido[] grupos = NaOrdemDaConfiguracao(
            formulario.Grupos.Where(static grupo => grupo.Grupo is not null), static grupo => grupo.Grupo!, adotados => OrdemDaConfiguracao.Grupos(adotados, dono));

        return
        [
            .. DaLista($"{lista}.itens", Adotados(formulario.Itens), itens => OrdemDaConfiguracao.Campos(itens, dono)),
            .. DaLista($"{lista}.paginas", [.. formulario.Paginas.Where(static pagina => pagina.Pagina is not null).Select(static pagina => (pagina.Pagina!, pagina.PosicaoNoDocumento))], OrdemDaConfiguracao.Paginas),
            .. DaLista($"{lista}.termos", [.. formulario.Termos.Where(static termo => termo.Termo is not null).Select(static termo => (termo.Termo!, termo.PosicaoNoDocumento))], OrdemDaConfiguracao.TermosDoFormulario),
            .. DaLista($"{lista}.grupos", [.. grupos.Select(static grupo => (grupo.Grupo!, grupo.PosicaoNoDocumento))], adotados => OrdemDaConfiguracao.Grupos(adotados, dono)),
            .. grupos.SelectMany((grupo, posicao) => DaLista($"{lista}.grupos[{posicao}].subitens", Adotados(grupo.Campos), OrdemDaConfiguracao.CamposDoGrupo)),
        ];
    }

    private static (FatoColetado Item, int PosicaoDeOrigem)[] Adotados(IEnumerable<ItemLido> itens) =>
        [.. itens.Where(static item => item.Item is not null).Select(static item => (item.Item!, item.PosicaoNoDocumento))];

    /// <summary>As partes lidas que a leitura adotou, na ordem em que a configuração as entrega.</summary>
    private static TLido[] NaOrdemDaConfiguracao<TLido, TParte>(
        IEnumerable<TLido> adotados, Func<TLido, TParte> parte, Func<IEnumerable<TParte>, IOrderedEnumerable<TParte>> ordem)
        where TParte : class
    {
        TLido[] lidos = [.. adotados];
        return [.. ordem(lidos.Select(parte)).Select(adotada => lidos.First(lido => ReferenceEquals(parte(lido), adotada)))];
    }

    private static IEnumerable<OrigemNoDocumento> DaLista<T>(
        string lista, (T Item, int PosicaoDeOrigem)[] adotados, Func<IEnumerable<T>, IOrderedEnumerable<T>> ordem)
        where T : class =>
        adotados.Length == 0 ? [] : [OrigemNoDocumento.DaLista(lista, adotados, ordem, [])];

    private static IOrderedEnumerable<T> NaOrdemEnviada<T>(IEnumerable<T> itens) => itens.OrderBy(static _ => 0);
}
