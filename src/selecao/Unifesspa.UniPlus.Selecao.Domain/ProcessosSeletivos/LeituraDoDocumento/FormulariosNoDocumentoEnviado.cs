namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A posição, no documento da retificação, das páginas, itens, grupos e subitens de cada formulário e das condições deles. A
/// configuração entrega o item pela ordem que ele declara, e o documento pode trazê-lo em qualquer posição: a parte se acha pelo
/// código, e a que o documento não traz, porque o congelamento a acrescentou, fica sem posição.
/// </summary>
internal static class FormulariosNoDocumentoEnviado
{
    internal static OrigemNoDocumento Origem(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(configuracao);
        return OrigemNoDocumento.DasPosicoes(OrdemDaConfiguracao.Formularios(configuracao.Coleta.Formularios)
            .SelectMany((formulario, indice) => documento.Formularios.FirstOrDefault(enviado => enviado.Codigo == formulario.Codigo.Valor) is { } enviado
                ? DoFormulario(new(configuracao.Coleta, formulario, enviado, $"{PartesRecusadasDaColeta.ListaDosFormularios}[{indice}]")) : [])
            .ToDictionary(static lista => lista.Lista, static lista => lista.Posicoes, StringComparer.Ordinal));
    }

    private static IEnumerable<(string Lista, IReadOnlyList<int> Posicoes)> DoFormulario(Formulario formulario) =>
        [.. DasPaginas(formulario), .. DosTermos(formulario), .. DosItens(formulario), .. DosGrupos(formulario)];

    private static IEnumerable<(string, IReadOnlyList<int>)> DasPaginas(Formulario formulario) =>
        DaLista($"{formulario.Lugar}.paginas", OrdemDaConfiguracao.Paginas(formulario.Gravado.Paginas), static pagina => pagina.Codigo,
            formulario.Enviado.Paginas, static pagina => (pagina.Codigo, pagina.PosicaoNoDocumento),
            static (lugar, pagina, enviada) => CondicoesNoDocumentoEnviado.Listas($"{lugar}.exibicao", pagina.Exibicao, enviada.Exibicao));

    // A posição dos termos vem da leitura dos formulários; aqui só as condições de cada um.
    private static IEnumerable<(string, IReadOnlyList<int>)> DosTermos(Formulario formulario) =>
        DaLista($"{formulario.Lugar}.termos", OrdemDaConfiguracao.TermosDoFormulario(formulario.Coleta.TermosDo(formulario.Gravado)), static termo => termo.Codigo,
            formulario.Enviado.Termos, static termo => (termo.Codigo, termo.PosicaoNoDocumento),
            static (lugar, termo, enviado) => DaExibicaoEDaObrigatoriedade(lugar, new(termo.Exibicao, termo.Obrigatoriedade), enviado.Exibicao, enviado.Obrigatoriedade)).Skip(1);

    private static IEnumerable<(string, IReadOnlyList<int>)> DosItens(Formulario formulario) =>
        DosCampos($"{formulario.Lugar}.itens", OrdemDaConfiguracao.Campos(formulario.Coleta.ItensDo(formulario.Gravado), [formulario.Gravado]), formulario.Enviado.Itens);

    private static IEnumerable<(string, IReadOnlyList<int>)> DosGrupos(Formulario formulario) =>
        DaLista($"{formulario.Lugar}.grupos", OrdemDaConfiguracao.Grupos(formulario.Coleta.GruposDo(formulario.Gravado), [formulario.Gravado]), static grupo => grupo.Codigo,
            formulario.Enviado.Grupos, static grupo => (grupo.Codigo, grupo.PosicaoNoDocumento), DoGrupo);

    private static IEnumerable<(string, IReadOnlyList<int>?)> DoGrupo(string lugar, GrupoColetado grupo, GrupoNoDocumento enviado) =>
    [
        .. DaExibicaoEDaObrigatoriedade(lugar, grupo.Regras, enviado.Exibicao, enviado.Obrigatoriedade),
        .. DosCampos($"{lugar}.subitens", OrdemDaConfiguracao.CamposDoGrupo(grupo.Subitens), enviado.Subitens).Select(static lista => (lista.Item1, (IReadOnlyList<int>?)lista.Item2)),
    ];

    private static IEnumerable<(string, IReadOnlyList<int>)> DosCampos(string lista, IEnumerable<DadoColetado> campos, IReadOnlyList<ItemNoDocumento> enviados) =>
        DaLista(lista, campos, static campo => campo.DadoCodigo, enviados, static item => (item.CodigoDoDado, item.PosicaoNoDocumento),
            static (lugar, campo, enviado) =>
            [
                .. DaExibicaoEDaObrigatoriedade(lugar, new(campo.Exibicao, campo.Obrigatoriedade), enviado.Exibicao, enviado.Obrigatoriedade),
                .. CondicoesNoDocumentoEnviado.Listas($"{lugar}.impedimento.quando", campo.Impedimento?.Quando, enviado.Impedimento?.Quando),
                .. DasRestricoes($"{lugar}.restricoes", campo.Restricoes, enviado.Restricoes),
            ]);

    private static IEnumerable<(string, IReadOnlyList<int>?)> DaExibicaoEDaObrigatoriedade(
        string lugar, ExibicaoEObrigatoriedade regras, IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? exibicao, ObrigatoriedadeNoDocumento? obrigatoriedade) =>
    [
        .. CondicoesNoDocumentoEnviado.Listas($"{lugar}.exibicao", regras.Exibicao, exibicao),
        .. CondicoesNoDocumentoEnviado.Listas($"{lugar}.obrigatoriedade.quando", regras.Obrigatoriedade.Predicado, obrigatoriedade?.Quando),
    ];

    private static IEnumerable<(string, IReadOnlyList<int>?)> DasRestricoes(string lista, IReadOnlyList<RestricaoValor> restricoes, IReadOnlyList<RestricaoDeValorNoDocumento> enviadas) =>
    [
        (lista, PartesNoDocumentoEnviado.Posicoes(restricoes, enviadas, static enviada => enviada.PosicaoNoDocumento, static (restricao, enviada) => restricao.Tipo.Codigo() == enviada.Tipo)),
        .. restricoes.SelectMany((restricao, indice) => restricao is OpcoesPermitidas permitidas && enviadas.FirstOrDefault(enviada => enviada.Tipo == restricao.Tipo.Codigo()) is { } enviada
            ? DasEntradas($"{lista}[{indice}].entradas", permitidas.Entradas, enviada.Entradas) : []),
    ];

    private static IEnumerable<(string, IReadOnlyList<int>?)> DasEntradas(string lista, IReadOnlyList<OpcoesCondicionadas> entradas, IReadOnlyList<EntradaDeOpcoesNoDocumento> enviadas)
    {
        IReadOnlyList<int>? posicoes = PartesNoDocumentoEnviado.Posicoes(entradas, Enumerable.Range(0, enviadas.Count), static posicao => posicao,
            (entrada, posicao) => entrada.Valores.SetEquals(enviadas[posicao].Valores) && CondicoesNoDocumentoEnviado.MesmaCondicao(entrada.Quando, enviadas[posicao].Quando));
        return posicoes is null
            ? []
            : [(lista, posicoes), .. entradas.SelectMany((entrada, indice) =>
                CondicoesNoDocumentoEnviado.Listas($"{lista}[{indice}].quando", entrada.Quando, enviadas[posicoes[indice]].Quando))];
    }

    private static IEnumerable<(string, IReadOnlyList<int>)> DaLista<TParte, TEnviada>(
        string lista, IEnumerable<TParte> partes, Func<TParte, string> codigo,
        IReadOnlyList<TEnviada> enviadas, Func<TEnviada, (string? Codigo, int Posicao)> enviada,
        Func<string, TParte, TEnviada, IEnumerable<(string, IReadOnlyList<int>?)>> dentro)
        where TEnviada : class
    {
        (TParte Parte, TEnviada? Enviada)[] pares = [.. partes.Select(parte => (parte, enviadas.FirstOrDefault(e => enviada(e).Codigo == codigo(parte))))];
        return
        [
            (lista, [.. pares.Select(par => par.Enviada is null ? OrigemNoDocumento.SemOrigem : enviada(par.Enviada).Posicao)]),
            .. PartesNoDocumentoEnviado.Achadas(pares.SelectMany((par, indice) => par.Enviada is null ? [] : dentro($"{lista}[{indice}]", par.Parte, par.Enviada))),
        ];
    }

    private sealed record Formulario(ColetaDeclarada Coleta, FormularioProcesso Gravado, FormularioNoDocumento Enviado, string Lugar);
}
