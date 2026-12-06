namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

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
    internal static IEnumerable<OrigemNoDocumento> Origens(FormularioLido[] formularios, CalculoLido[] calculos)
    {
        FormularioLido[] adotados = AdotadosNaOrdemDaConfiguracao(formularios);

        return
        [
            .. DaLista(
                PartesRecusadasDaColeta.ListaDosFormularios,
                [.. adotados.Select(static formulario => (formulario.Formulario!, formulario.PosicaoNoDocumento))],
                OrdemDaConfiguracao.Formularios),
            .. adotados.SelectMany(static (formulario, posicao) => DosTermos(formulario, $"{PartesRecusadasDaColeta.ListaDosFormularios}[{posicao}]")),
            DaColeta(adotados),
            .. DosCalculos(calculos),
        ];
    }

    private static IEnumerable<OrigemNoDocumento> DosCalculos(CalculoLido[] calculos) =>
        DaLista(
            PartesRecusadasDaColeta.ListaDosCalculos,
            [.. calculos.Where(static calculo => calculo.Configuracao is not null).Select(static calculo => (calculo.Configuracao!, calculo.PosicaoNoDocumento))],
            NaOrdemEnviada);

    private static OrigemNoDocumento DaColeta(FormularioLido[] adotados)
    {
        Dictionary<object, int> posicoes = new(ReferenceEqualityComparer.Instance);
        foreach (FormularioLido formulario in adotados)
        {
            GuardarAsPosicoes(posicoes, formulario);
        }

        return OrigemNoDocumento.DasPartes(Listas([.. adotados.Select(NaColeta)], posicoes), posicoes);
    }

    /// <summary>Os formulários que a leitura adotou, na ordem em que a configuração os entrega: a posição de cada um nomeia as listas dele.</summary>
    internal static FormularioLido[] AdotadosNaOrdemDaConfiguracao(IEnumerable<FormularioLido> formularios) =>
        NaOrdemDaConfiguracao(
            formularios.Where(static formulario => !formulario.Recusado), static formulario => formulario.Formulario!, OrdemDaConfiguracao.Formularios);

    /// <summary>
    /// As listas de itens, grupos, campos de grupo e páginas de cada formulário, uma só montagem para a leitura do documento e para a
    /// coleta que a recópia refez: cada lista traz, na ordem em que a configuração entrega as partes, a posição de cada uma no documento,
    /// ou <see cref="OrigemNoDocumento.SemOrigem"/> para a que o documento não trouxe. Os formulários e as partes se nomeiam pela posição
    /// canônica (<c>formularios[1].itens</c>, <c>formularios[1].grupos[0].subitens</c>).
    /// </summary>
    internal static IReadOnlyDictionary<string, IReadOnlyList<int>> Listas(
        IEnumerable<FormularioNaColeta> formularios, IReadOnlyDictionary<object, int> posicoes) =>
        PartesDasListas(formularios).ToDictionary(
            static lista => lista.Nome,
            lista => (IReadOnlyList<int>)[.. lista.Partes.Select(parte => posicoes.GetValueOrDefault(parte, OrigemNoDocumento.SemOrigem))],
            StringComparer.Ordinal);

    /// <summary>
    /// A posição de cada parte da coleta no documento que exporta a declaração: a que ela tem na própria lista, na ordem da configuração.
    /// A retificação parte da exportação da versão vigente, e a coleta que o congelamento refaz depois se compara com ela.
    /// </summary>
    internal static IReadOnlyDictionary<object, int> PosicoesNaExportacao(ConfiguracaoDeclarada declaracao)
    {
        Dictionary<object, int> posicoes = new(ReferenceEqualityComparer.Instance);
        foreach ((string _, IReadOnlyList<object> partes) in PartesDasListas(DaDeclaracao(declaracao)))
        {
            for (int posicao = 0; posicao < partes.Count; posicao++)
            {
                posicoes.TryAdd(partes[posicao], posicao);
            }
        }

        return posicoes;
    }

    private static IEnumerable<(string Nome, IReadOnlyList<object> Partes)> PartesDasListas(IEnumerable<FormularioNaColeta> formularios)
    {
        FormularioNaColeta[] ordenados = NaOrdemDaConfiguracao(formularios, static formulario => formulario.Formulario, OrdemDaConfiguracao.Formularios);

        return ordenados.SelectMany((formulario, posicao) => DoFormulario(formulario, $"{PartesRecusadasDaColeta.ListaDosFormularios}[{posicao}]"));
    }

    /// <summary>As listas da coleta refeitas sobre a declaração, com a posição no documento que a origem guarda de cada parte que continua nela.</summary>
    internal static IReadOnlyDictionary<string, IReadOnlyList<int>> Refeitas(ConfiguracaoDeclarada declaracao, OrigemNoDocumento origem) =>
        Listas(DaDeclaracao(declaracao), origem.PosicoesDasPartes);

    private static IEnumerable<FormularioNaColeta> DaDeclaracao(ConfiguracaoDeclarada declaracao) =>
        declaracao.Coleta.Formularios.Select(formulario => new FormularioNaColeta(
            formulario,
            [.. declaracao.Coleta.Itens.Where(item => item.FormularioId == formulario.Id)],
            [.. declaracao.Coleta.GruposDo(formulario)],
            formulario.Paginas));

    private static FormularioNaColeta NaColeta(FormularioLido formulario) => new(
        formulario.Formulario!,
        [.. formulario.Itens.Where(static item => item.Item is not null).Select(static item => item.Item!)],
        [.. formulario.Grupos.Where(static grupo => grupo.Grupo is not null).Select(static grupo => grupo.Grupo!)],
        [.. formulario.Paginas.Where(static pagina => pagina.Pagina is not null).Select(static pagina => pagina.Pagina!)]);

    private static void GuardarAsPosicoes(Dictionary<object, int> posicoes, FormularioLido formulario)
    {
        foreach (ItemLido item in formulario.Itens.Concat(formulario.Grupos.SelectMany(static grupo => grupo.Campos)).Where(static item => item.Item is not null))
        {
            posicoes[item.Item!] = item.PosicaoNoDocumento;
        }

        foreach (GrupoLido grupo in formulario.Grupos.Where(static grupo => grupo.Grupo is not null))
        {
            posicoes[grupo.Grupo!] = grupo.PosicaoNoDocumento;
        }

        foreach (PaginaLida pagina in formulario.Paginas.Where(static pagina => pagina.Pagina is not null))
        {
            posicoes[pagina.Pagina!] = pagina.PosicaoNoDocumento;
        }
    }

    private static IEnumerable<OrigemNoDocumento> DosTermos(FormularioLido formulario, string lista) =>
        DaLista(
            PartesRecusadasDaColeta.ListaDeTermosDoFormulario(lista),
            [.. formulario.Termos.Where(static termo => termo.Termo is not null).Select(static termo => (termo.Termo!, termo.PosicaoNoDocumento))],
            OrdemDaConfiguracao.TermosDoFormulario);

    private static IEnumerable<(string Nome, IReadOnlyList<object> Partes)> DoFormulario(FormularioNaColeta formulario, string lista)
    {
        FormularioProcesso[] dono = [formulario.Formulario];
        GrupoColetado[] grupos = [.. OrdemDaConfiguracao.Grupos(formulario.Grupos, dono)];
        IEnumerable<(string, IReadOnlyList<object>)> subitens = grupos.Select(
            (grupo, posicao) => (PartesRecusadasDaColeta.DoGrupo(lista, posicao) + ".subitens", Partes(OrdemDaConfiguracao.CamposDoGrupo(grupo.Subitens))));

        return new[]
            {
                (PartesRecusadasDaColeta.ListaDeItensDoFormulario(lista), Partes(OrdemDaConfiguracao.Campos(formulario.Itens, dono))),
                ($"{lista}.paginas", Partes(OrdemDaConfiguracao.Paginas(formulario.Paginas))),
                (PartesRecusadasDaColeta.ListaDeGruposDoFormulario(lista), Partes(grupos)),
            }
            .Concat(subitens)
            .Where(static lista => lista.Item2.Count > 0);
    }

    private static IReadOnlyList<object> Partes<T>(IEnumerable<T> naOrdemDaConfiguracao)
        where T : class => [.. naOrdemDaConfiguracao];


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

/// <summary>Os itens, os grupos e as páginas de um formulário na coleta, para montar a origem das listas dele.</summary>
internal sealed record FormularioNaColeta(
    FormularioProcesso Formulario, IReadOnlyList<DadoColetado> Itens, IReadOnlyList<GrupoColetado> Grupos, IReadOnlyList<PaginaDoFormulario> Paginas);
