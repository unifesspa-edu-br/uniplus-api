namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>
/// As partes recusadas da coleta como a conferência as conhece. O formulário recusado vem por inteiro, com as causas dele e das partes,
/// na lista dos formulários. O formulário adotado tem o caminho da lista dele, pela posição na ordem da configuração (<c>formularios[0].itens</c>), e as
/// partes recusadas nele se identificam pelo código, não pela posição. A causa aponta o documento pela posição enviada.
/// </summary>
internal static class PartesRecusadasDaColeta
{
    internal const string ListaDosFormularios = "formularios";
    internal const string ListaDosCalculos = "coleta.calculosDosDados";

    internal static string DoCalculo(int posicao) => $"{ListaDosCalculos}[{posicao}]";

    internal static string DaRegraDoCalculo(int posicao) => $"regras[{posicao}]";

    internal static string DasCondicoesDaRegra(int posicao) => DaRegraDoCalculo(posicao) + ".quando";

    internal static string DaClausulaDoCalculo(int posicaoDoCalculo, int posicaoDaRegra, int posicaoDaClausula) =>
        $"{DoCalculo(posicaoDoCalculo)}.{DasCondicoesDaRegra(posicaoDaRegra)}[{posicaoDaClausula}]";

    internal static string ListaDeItensDoFormulario(string formulario) => ListaDoFormulario(formulario, "itens");

    internal static string ListaDeGruposDoFormulario(string formulario) => ListaDoFormulario(formulario, "grupos");

    internal static string ListaDeTermosDoFormulario(string formulario) => ListaDoFormulario(formulario, "termos");

    internal static string DoItem(string formulario, int posicao) => $"{ListaDeItensDoFormulario(formulario)}[{posicao}]";

    internal static string DoGrupo(string formulario, int posicao) => $"{ListaDeGruposDoFormulario(formulario)}[{posicao}]";

    internal static string DoTermo(string formulario, int posicao) => $"{ListaDeTermosDoFormulario(formulario)}[{posicao}]";

    private static string ListaDoFormulario(string formulario, string lista) =>
        string.IsNullOrEmpty(formulario) ? lista : $"{formulario}.{lista}";

    private static bool EListaDeItensDoFormulario(string caminho) =>
        caminho.StartsWith(ListaDosFormularios + "[", StringComparison.Ordinal)
        && caminho.EndsWith("." + ListaDeItensDoFormulario(string.Empty), StringComparison.Ordinal);

    internal static IEnumerable<string> DadosRecusados(OrigemNoDocumento origem) =>
        origem.PartesRecusadas.SelectMany(static parte => parte.DadosDaParteRecusada.Concat(
            parte.Chave is not null && (parte.Caminho == ListaDosCalculos
                || EListaDeItensDoFormulario(parte.Caminho)) ? [parte.Chave] : []));

    internal static IEnumerable<ParteRecusada> DosFormularios(IReadOnlyList<FormularioLido> formularios)
    {
        ArgumentNullException.ThrowIfNull(formularios);

        Dictionary<FormularioLido, int> posicoes = new(ReferenceEqualityComparer.Instance);
        foreach ((FormularioLido adotado, int posicao) in ListasDaColeta.AdotadosNaOrdemDaConfiguracao(formularios).Select(static (adotado, posicao) => (adotado, posicao)))
        {
            posicoes[adotado] = posicao;
        }

        return formularios.SelectMany(formulario => formulario.Recusado
            ? DoFormularioRecusado(formulario)
            : DasPartesDoFormularioAdotado(formulario, posicoes[formulario]));
    }

    internal static IEnumerable<ParteRecusada> DosCalculos(IReadOnlyList<CalculoLido> calculos) =>
        calculos.SelectMany(static calculo => calculo.Recusas.Select(recusa => Parte(
            ListaDosCalculos, calculo.CodigoDoDado, calculo.PosicaoNoDocumento, recusa.NoCaminhoDoItem(DoCalculo(calculo.PosicaoNoDocumento)))));

    private static IEnumerable<ParteRecusada> DoFormularioRecusado(FormularioLido formulario)
    {
        string caminho = $"{ListaDosFormularios}[{formulario.PosicaoNoDocumento}]";
        IEnumerable<FieldError> causas =
        [
            .. formulario.Recusas,
            .. formulario.Itens.SelectMany(static item => CausasDoItem(item, DoItem(string.Empty, item.PosicaoNoDocumento))),
            .. formulario.Grupos.SelectMany(static grupo => CausasDoGrupo(grupo, DoGrupo(string.Empty, grupo.PosicaoNoDocumento))),
            .. formulario.Termos.SelectMany(static termo => termo.Recusas.Select(recusa => recusa.NoCaminhoDoItem(DoTermo(string.Empty, termo.PosicaoNoDocumento)))),
        ];

        string[] dados = DadosDoFormulario(formulario);
        return causas.Select(causa => Parte(ListaDosFormularios, formulario.Codigo, formulario.PosicaoNoDocumento,
            causa.NoCaminhoDoItem(caminho)) with
        { DadosDaParteRecusada = dados });
    }

    private static string[] DadosDoFormulario(FormularioLido formulario) =>
        [.. formulario.Itens.Select(static item => item.CodigoDoDado)
            .Concat(formulario.Grupos.SelectMany(static grupo => grupo.Campos.Select(static campo => campo.CodigoDoDado)))
            .Where(static codigo => !string.IsNullOrWhiteSpace(codigo)).Select(static codigo => codigo!)];

    private static IEnumerable<ParteRecusada> DasPartesDoFormularioAdotado(FormularioLido formulario, int canonica)
    {
        string lista = $"{ListaDosFormularios}[{canonica}]";
        string caminho = $"{ListaDosFormularios}[{formulario.PosicaoNoDocumento}]";

        return
        [
            .. formulario.Itens.SelectMany(item => Da(
                ListaDeItensDoFormulario(lista), item.CodigoDoDado, item.PosicaoNoDocumento, CausasDoItem(item, DoItem(caminho, item.PosicaoNoDocumento)))),
            .. formulario.Grupos.SelectMany(grupo => Da(
                ListaDeGruposDoFormulario(lista), grupo.Codigo, grupo.PosicaoNoDocumento, CausasDoGrupo(grupo, DoGrupo(caminho, grupo.PosicaoNoDocumento)))),
            .. formulario.Termos.SelectMany(termo => Da(
                ListaDeTermosDoFormulario(lista), termo.Codigo, termo.PosicaoNoDocumento, termo.Recusas.Select(recusa => recusa.NoCaminhoDoItem(DoTermo(caminho, termo.PosicaoNoDocumento))))),
        ];
    }

    // A causa de um item e a das opções dele, no campo relativo ao ponto de partida dado.
    private static IEnumerable<FieldError> CausasDoItem(ItemLido item, string partida) =>
    [
        .. item.Recusas.Select(recusa => recusa.NoCaminhoDoItem(partida)),
        .. item.Opcoes.Recusadas.Select(opcao => opcao.Causa.NoCaminhoDoItem($"{partida}.opcoes[{opcao.PosicaoNoDocumento}]")),
    ];

    private static IEnumerable<FieldError> CausasDoGrupo(GrupoLido grupo, string partida) =>
    [
        .. grupo.Recusas.Select(recusa => recusa.NoCaminhoDoItem(partida)),
        .. grupo.Campos.SelectMany(campo => campo.Opcoes.Recusadas.Select(opcao =>
            opcao.Causa.NoCaminhoDoItem($"{partida}.subitens[{campo.PosicaoNoDocumento}].opcoes[{opcao.PosicaoNoDocumento}]"))),
    ];

    private static IEnumerable<ParteRecusada> Da(string lista, string? chave, int posicao, IEnumerable<FieldError> causas) =>
        causas.Select(causa => Parte(lista, chave, posicao, causa));

    private static ParteRecusada Parte(string lista, string? chave, int posicao, FieldError causa) =>
        new(lista, chave, posicao, causa with { Field = PonteiroNoDocumento.Converter(causa.Field, OrigemNoDocumento.Identidade) });
}
