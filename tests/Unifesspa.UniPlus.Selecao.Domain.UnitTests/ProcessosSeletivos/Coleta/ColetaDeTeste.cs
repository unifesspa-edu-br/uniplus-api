namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>Monta a coleta de um formulário só com o que a conferência olha: o dado de cada campo e o que as regras citam.</summary>
internal static class ColetaDeTeste
{
    internal static FormularioDeclarado Obrigatorio(string codigo, FaseCronograma fase) =>
        new(CodigoDoFormulario.Criar(codigo).Value!, fase.Id, Obrigatorio: true);

    internal static FormularioDeclarado Facultativo(string codigo, FaseCronograma fase) =>
        new(CodigoDoFormulario.Criar(codigo).Value!, fase.Id, Obrigatorio: false);

    internal static ColetaDoFormulario Coleta(FormularioDeclarado formulario, params string[] dados) =>
        new(formulario, [.. dados.Select(static (dado, indice) => new ItemDoGrafo(dado, indice + 1, null, []))], [], [], []);

    internal static ColetaDoFormulario ColetaComGrupo(FormularioDeclarado formulario, string grupo, params string[] camposDoGrupo) =>
        new(
            formulario,
            [],
            [new GrupoDoGrafo(grupo, 1, null, [], [.. camposDoGrupo.Select(static (campo, indice) => new ItemDoGrafo(campo, indice + 1, null, []))])],
            [],
            []);

    /// <summary>A coleta com uma regra por parte do grafo, cada dado citado na própria condição da exibição: o que a conferência lê das regras.</summary>
    internal static ColetaDoFormulario ComAsRegrasDoGrafo(this ColetaDoFormulario coleta) =>
        coleta with
        {
            Regras =
            [
                .. coleta.Itens.Select((item, posicao) => Regra($"itens[{posicao}]", item.DadosCitados, item.Ordem)),
                .. coleta.Grupos.Select((grupo, posicao) => Regra($"grupos[{posicao}]", grupo.DadosCitados, grupo.Ordem)),
                .. coleta.Grupos.SelectMany((grupo, posicao) => grupo.Subitens.Select((campo, indice) =>
                    Regra($"grupos[{posicao}].subitens[{indice}]", campo.DadosCitados, grupo.Ordem, grupo.Codigo, campo.Ordem) with { IndiceDoGrupo = posicao })),
                .. coleta.Secoes.Select((pagina, posicao) => Regra(
                    $"paginas[{posicao}]", pagina.DadosCitados, GrafoDoFormulario.PosicaoDaPagina(pagina, coleta.Secoes, coleta.Itens, coleta.Grupos))),
                .. coleta.Termos.Select((termo, posicao) => Regra($"termos[{posicao}]", termo.DadosCitados, DependenciasDoFormulario.PosicaoDosTermos)),
            ],
        };

    internal static RegraDoFormulario Regra(
        string caminho, IEnumerable<string> citados, long posicao, string? grupo = null, int? ordemNoGrupo = null) =>
        new(caminho, [.. citados.Select(static (dado, indice) => new CitacaoDaRegra(dado, $"exibicao[0][{indice}].codigoDoDado"))], grupo, posicao, ordemNoGrupo);
}
