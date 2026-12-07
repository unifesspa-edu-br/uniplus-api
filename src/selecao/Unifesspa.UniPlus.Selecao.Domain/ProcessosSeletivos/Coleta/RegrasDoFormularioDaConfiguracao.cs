namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As regras que citam dados num formulário, lidas das entidades dele, com a posição de cada parte na ordem do documento: o campo, o
/// grupo, o campo do grupo, a página e o termo. Os dados citados vêm das condições de cada regra, nunca do grafo de dependências.
/// </summary>
internal static class RegrasDoFormularioDaConfiguracao
{
    internal static IReadOnlyList<RegraDoFormulario> De(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, ColetaDoFormulario coleta)
    {
        FormularioProcesso[] doFormulario = [formulario];
        DadoColetado[] itens = [.. OrdemDaConfiguracao.Campos(configuracao.Coleta.ItensDo(formulario), doFormulario)];
        GrupoColetado[] grupos = [.. OrdemDaConfiguracao.Grupos(configuracao.Coleta.GruposDo(formulario), doFormulario)];

        return
        [
            .. itens.Select((item, posicao) => DoCampo($"itens[{posicao}]", item, item.Ordem, null, null)),
            .. grupos.Select((grupo, posicao) => DoGrupo($"grupos[{posicao}]", grupo)),
            .. grupos.SelectMany((grupo, posicao) => DosCamposDoGrupo(posicao, grupo)),
            .. OrdemDaConfiguracao.Paginas(formulario.Paginas).Select((pagina, posicao) => DaPagina(posicao, pagina, coleta)),
            .. OrdemDaConfiguracao.TermosDoFormulario(configuracao.Coleta.TermosDo(formulario)).Select(DoTermo),
        ];
    }

    private static RegraDoFormulario DoCampo(string caminho, DadoColetado campo, long posicao, string? grupo, int? ordemNoGrupo) =>
        new(
            caminho,
            [
                .. CitacaoDaRegra.DoPredicado(campo.Exibicao, "exibicao"),
                .. CitacaoDaRegra.DoPredicado(campo.Obrigatoriedade.Predicado, "obrigatoriedade.quando"),
                .. CitacaoDaRegra.DasRestricoes(campo.Restricoes),
                .. CitacaoDaRegra.DoPredicado(campo.Impedimento?.Quando, "impedimento.quando")
                    .Where(citacao => !string.Equals(citacao.Dado, campo.DadoCodigo, StringComparison.Ordinal)),
            ],
            grupo,
            posicao,
            ordemNoGrupo)
        { Identidade = $"o item '{campo.DadoCodigo}'" };

    private static RegraDoFormulario DoGrupo(string caminho, GrupoColetado grupo) =>
        new(
            caminho,
            [.. CitacaoDaRegra.DoPredicado(grupo.Exibicao, "exibicao"), .. CitacaoDaRegra.DoPredicado(grupo.Obrigatoriedade.Predicado, "obrigatoriedade.quando")],
            null,
            grupo.Ordem)
        { Identidade = $"o grupo '{grupo.Codigo}'" };

    private static IEnumerable<RegraDoFormulario> DosCamposDoGrupo(int indice, GrupoColetado grupo) =>
        OrdemDaConfiguracao.CamposDoGrupo(grupo.Subitens)
            .Select((campo, posicao) => DoCampo($"grupos[{indice}].subitens[{posicao}]", campo, grupo.Ordem, grupo.Codigo, campo.Ordem) with { IndiceDoGrupo = indice });

    private static RegraDoFormulario DaPagina(int posicao, PaginaDoFormulario pagina, ColetaDoFormulario coleta) =>
        new(
            $"paginas[{posicao}]",
            [.. CitacaoDaRegra.DoPredicado(pagina.Exibicao, "exibicao")],
            null,
            GrafoDoFormulario.PosicaoDaPagina(pagina.ParaGrafo(), coleta.Secoes, coleta.Itens, coleta.Grupos))
        { Identidade = $"a exibição da seção '{pagina.Codigo}'" };

    internal static RegraDoFormulario DaRegraNaoDeclarada(RegraNaoDeclarada regra, ColetaDoFormulario coleta) =>
        new(
            regra.Pagina is null ? $"termos[{regra.PosicaoEnviada}]" : $"paginas[{regra.PosicaoEnviada}]",
            [.. CitacaoDaRegra.DoPredicado(regra.Exibicao, "exibicao"), .. CitacaoDaRegra.DoPredicado(regra.PredicadoDaObrigatoriedade, "obrigatoriedade.quando")],
            null,
            regra.Pagina is { } pagina ? GrafoDoFormulario.PosicaoDaPagina(pagina, [.. coleta.Secoes, pagina], coleta.Itens, coleta.Grupos)
                : DependenciasDoFormulario.PosicaoDosTermos);

    private static RegraDoFormulario DoTermo(TermoExigidoFormulario termo, int posicao) =>
        new(
            $"termos[{posicao}]",
            [.. CitacaoDaRegra.DoPredicado(termo.Exibicao, "exibicao"), .. CitacaoDaRegra.DoPredicado(termo.Obrigatoriedade.Predicado, "obrigatoriedade.quando")],
            null,
            DependenciasDoFormulario.PosicaoDosTermos)
        { Identidade = $"o termo '{termo.Codigo}'" };
}
