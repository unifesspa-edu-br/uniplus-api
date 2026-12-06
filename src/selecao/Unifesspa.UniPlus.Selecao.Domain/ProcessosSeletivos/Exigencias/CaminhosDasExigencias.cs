namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O caminho em que cada exigência aparece, para a recusa apontar o campo certo. Na gravação é o do pedido, com a
/// posição do item em cada lista que o caminho atravessa; no documento da configuração a exigência é de uma lista
/// única, e o caminho é a posição nela.
/// </summary>
public static class CaminhosDasExigencias
{
    /// <summary>O nome da lista de regras de comprovação no pedido de gravação das exigências.</summary>
    public const string ListaDasRegrasNoPedido = "regrasDeComprovacao";

    /// <summary>
    /// O caminho de cada regra no pedido, na ordem de <see cref="RegraDeComprovacao.EnumerarRegraEItens"/>: o caminho da regra
    /// sem grupo vem em <paramref name="caminhosDasRegrasSemGrupo"/> (um por regra, na mesma ordem, nem sempre em sequência quando
    /// só parte das regras do pedido é conferida), e cada item de grupo fica dentro de <c>itens[]</c> da regra que o contém.
    /// </summary>
    public static IReadOnlyList<string> DasRegras(IReadOnlyList<RegraDeComprovacao> regrasSemGrupo, IReadOnlyList<string> caminhosDasRegrasSemGrupo)
    {
        ArgumentNullException.ThrowIfNull(regrasSemGrupo);
        ArgumentNullException.ThrowIfNull(caminhosDasRegrasSemGrupo);
        ExigirUmParaCada(caminhosDasRegrasSemGrupo, regrasSemGrupo.Count, nameof(caminhosDasRegrasSemGrupo));

        return [.. regrasSemGrupo.SelectMany((regra, posicao) => DaRegraEDosItens(regra, caminhosDasRegrasSemGrupo[posicao]))];
    }

    internal static IReadOnlyList<(RegraDeComprovacao Regra, string Caminho)> RegrasDaConfiguracao(ConfiguracaoDeclarada configuracao)
    {
        RegraDeComprovacao[] raizes = [.. configuracao.Exigencias.RegrasDeComprovacao.Where(static regra => regra.RegraQueContemId is null)];
        IReadOnlyList<string> caminhos = DasRegras(raizes, NaLista(PartesRecusadasDasExigencias.ListaDasRegras, raizes.Length));
        return [.. raizes.SelectMany(static raiz => raiz.EnumerarRegraEItens())
            .Select((regra, posicao) => (regra, caminhos[posicao]))];
    }

    /// <summary>
    /// O caminho do documento de cada regra de forma documento, na ordem de <paramref name="regras"/>;
    /// <paramref name="caminhosDasRegras"/> traz o caminho de cada uma delas.
    /// </summary>
    public static IReadOnlyList<string> DosDocumentos(IReadOnlyList<RegraDeComprovacao> regras, IReadOnlyList<string> caminhosDasRegras)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(caminhosDasRegras);
        ExigirUmParaCada(caminhosDasRegras, regras.Count, nameof(caminhosDasRegras));

        return [.. regras
            .Select((regra, posicao) => (regra, posicao))
            .Where(static par => par.regra.Forma == FormaDeComprovacao.Documento)
            .Select(par => DoDocumento(caminhosDasRegras[par.posicao]))];
    }

    /// <summary>O caminho do documento de uma regra de documento, dado o caminho da regra.</summary>
    public static string DoDocumento(string caminhoDaRegra)
    {
        ArgumentNullException.ThrowIfNull(caminhoDaRegra);
        return caminhoDaRegra + ".documento";
    }

    /// <summary>O caminho de cada uma das <paramref name="quantidade"/> exigências da lista única de nome <paramref name="lista"/>.</summary>
    public static IReadOnlyList<string> NaLista(string lista, int quantidade)
    {
        return NasPosicoes(lista, Enumerable.Range(0, quantidade));
    }

    /// <summary>O caminho de cada posição dada da lista de nome <paramref name="lista"/>, na ordem recebida.</summary>
    public static IReadOnlyList<string> NasPosicoes(string lista, IEnumerable<int> posicoes)
    {
        ArgumentNullException.ThrowIfNull(lista);
        ArgumentNullException.ThrowIfNull(posicoes);
        return [.. posicoes.Select(posicao => NaPosicao(lista, posicao))];
    }

    /// <summary>Recusa a lista de caminhos que não tem um caminho para cada exigência: o item apontaria o lugar errado.</summary>
    internal static void ExigirUmParaCada(IReadOnlyList<string> caminhos, int quantidadeDeExigencias, string parametro)
    {
        if (caminhos.Count != quantidadeDeExigencias)
        {
            throw new ArgumentException("Cada exigência precisa de um caminho, na mesma ordem.", parametro);
        }
    }

    internal static string DaExigencia(int posicao) => NaPosicao(PartesRecusadasDasExigencias.ListaDasExigencias, posicao);

    internal static string DoDadoComprovado(int posicaoDaExigencia, int posicaoDoDado) =>
        NaPosicao(DaExigencia(posicaoDaExigencia) + ".dadosComprovados", posicaoDoDado);

    private static string NaPosicao(string lista, int posicao) => $"{lista}[{posicao}]";

    private static IEnumerable<string> DaRegraEDosItens(RegraDeComprovacao regra, string caminho) =>
        [caminho, .. regra.Itens.SelectMany((item, posicao) => DaRegraEDosItens(item, NaPosicao(caminho + ".itens", posicao)))];
}
