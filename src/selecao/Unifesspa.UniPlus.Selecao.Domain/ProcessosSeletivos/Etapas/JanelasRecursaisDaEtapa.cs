namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// As janelas recursais que a etapa abre: de qual resultado preliminar cada uma corre, quando duas disputam o mesmo
/// resultado e como a reidratação da versão congelada as reconcilia com as linhas vivas.
/// </summary>
internal static class JanelasRecursaisDaEtapa
{
    internal const string AncoraForaDosPreliminares = "EtapaProcesso.AncoraNaoEhProdutoPreliminarDaEtapa";

    /// <summary>Os códigos das recusas da publicação de referência das janelas, para quem as projeta num item só.</summary>
    internal static readonly IReadOnlySet<string> CodigosDaAncora =
        new HashSet<string>([AncoraForaDosPreliminares], StringComparer.Ordinal);

    /// <summary>
    /// As recusas das publicações de referência, dadas na posição de cada recurso (<see cref="Guid.Empty"/> quando não foi
    /// encontrada): cada uma fora dos preliminares da etapa, no campo do próprio recurso, e depois o resultado preliminar que
    /// dois recursos disputam, no campo do segundo. A disputa só olha as publicações aceitas: a recusada não tem resultado
    /// preliminar a disputar.
    /// </summary>
    internal static IReadOnlyList<FieldError> Recusas(
        IEnumerable<ProdutoDaEtapa> produtos,
        bool notaVemDoEnem,
        IReadOnlyList<Guid> publicacoes)
    {
        bool[] fora = Fora(produtos, notaVemDoEnem, publicacoes);
        IEnumerable<FieldError> foraDosPreliminares = Enumerable.Range(0, publicacoes.Count)
            .Where(posicao => fora[posicao])
            .Select(static posicao => new FieldError(Campo(posicao), ViolacaoDaAncora()));
        return [.. foraDosPreliminares, .. Repetidas(publicacoes, fora)];
    }

    /// <summary>
    /// Só a disputa pelo mesmo resultado preliminar, para quem não pode julgar se a publicação está fora dos preliminares
    /// (a lista dos produtos teve parte recusada na leitura).
    /// </summary>
    internal static IReadOnlyList<FieldError> PublicacoesRepetidas(
        IEnumerable<ProdutoDaEtapa> produtos,
        bool notaVemDoEnem,
        IReadOnlyList<Guid> publicacoes) =>
        [.. Repetidas(publicacoes, Fora(produtos, notaVemDoEnem, publicacoes))];

    /// <summary>
    /// As recusas das publicações de referência para a lista dos recursos inteira, uma por código: com parte recusada na lista dos
    /// produtos, só a disputa pelo mesmo resultado preliminar, porque a publicação fora dos preliminares pode ser o produto recusado.
    /// </summary>
    internal static IReadOnlyList<DomainError> NaListaDosRecursos(
        IEnumerable<ProdutoDaEtapa> produtos, bool produtosComParteRecusada, bool notaVemDoEnem, IReadOnlyList<Guid> publicacoes)
    {
        IReadOnlyList<FieldError> recusas = produtosComParteRecusada
            ? PublicacoesRepetidas(produtos, notaVemDoEnem, publicacoes)
            : Recusas(produtos, notaVemDoEnem, publicacoes);
        return [.. recusas.Select(static recusa => recusa.Error).DistinctBy(static erro => erro.Code)];
    }

    // Na etapa de nota do ENEM o recurso não cabe de modo algum, e a regra do processo diz isso nomeando o caminho certo
    // (a regra de recurso da fase). Pedir aqui um preliminar que ela depois recusa mandaria o operador na direção errada.
    private static bool[] Fora(IEnumerable<ProdutoDaEtapa> produtos, bool notaVemDoEnem, IReadOnlyList<Guid> publicacoes)
    {
        HashSet<Guid> preliminares = Preliminares(produtos);
        return [.. publicacoes.Select(publicacao => !notaVemDoEnem && !preliminares.Contains(publicacao))];
    }

    // Dois prazos para a mesma publicação seriam ambíguos. A publicação vazia só chega na etapa de nota do ENEM, que não
    // conta o prazo de resultado preliminar algum.
    private static IEnumerable<FieldError> Repetidas(IReadOnlyList<Guid> publicacoes, bool[] fora)
    {
        HashSet<Guid> vistas = [];
        for (int posicao = 0; posicao < publicacoes.Count; posicao++)
        {
            if (!fora[posicao] && publicacoes[posicao] != Guid.Empty && !vistas.Add(publicacoes[posicao]))
            {
                yield return new FieldError(Campo(posicao), new DomainError(
                    EtapaProcessoErrorCodes.RecursoDuplicadoNaEtapa,
                    "Cada resultado preliminar da etapa abre um prazo só: declare um único recurso para cada um."));
            }
        }
    }

    private static string Campo(int posicao) => $"{EtapaDeclarada.ListaDosRecursos}[{posicao}].atoAncoraCodigo";

    private static HashSet<Guid> Preliminares(IEnumerable<ProdutoDaEtapa> produtos) =>
        [.. produtos.Where(static p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Select(static p => p.Id)];

    private static DomainError ViolacaoDaAncora() => new(
        AncoraForaDosPreliminares,
        "O prazo do recurso começa na publicação de um resultado preliminar desta etapa. Indique um resultado preliminar publicado por esta etapa.");
}
