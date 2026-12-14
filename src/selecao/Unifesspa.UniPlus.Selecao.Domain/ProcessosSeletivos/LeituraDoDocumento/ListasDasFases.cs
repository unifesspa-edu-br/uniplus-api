namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A origem das listas de cada fase adotada: os produtos, as bancas e os procedimentos de recurso. A fase guarda só o que a leitura
/// aceitou, em ordem canônica, e a causa de uma conferência que aponta o item pela posição dele na lista deve achar a posição em que
/// ele veio no documento, que o item recusado antes dele desloca.
/// </summary>
internal static class ListasDasFases
{
    internal static IEnumerable<OrigemNoDocumento> Origens(IReadOnlyList<FaseLida> lidas, OrigemNoDocumento posicoes, int anteriores = 0)
    {
        Dictionary<int, int> canonicaPorOrigem = PartesRecusadasDasFases.PosicoesCanonicas(lidas, posicoes, anteriores);

        return lidas
            .Where(static lida => lida.Fase is not null)
            .SelectMany(lida => Listas($"fases[{canonicaPorOrigem[lida.PosicaoNoDocumento]}]", lida.Itens)
                .Concat(ProcedimentosInformados($"fases[{canonicaPorOrigem[lida.PosicaoNoDocumento]}]", lida)));
    }

    // Os procedimentos da regra de recurso escrita, com os dados aceitos, para a conferência dos procedimentos de recurso.
    private static IEnumerable<OrigemNoDocumento> ProcedimentosInformados(string fase, FaseLida lida) =>
        lida.Itens.ProcedimentosInformados is not { } informados
            ? []
            : [OrigemNoDocumento.DosProcedimentosInformados([new(
                fase, $"fases[{lida.PosicaoNoDocumento}].{FaseDeclarada.ListaDosProcedimentosDeRecurso}", informados)])];

    private static IEnumerable<OrigemNoDocumento> Listas(string fase, ItensAdotadosDaFase itens) =>
        new[]
        {
            Lista(fase, FaseDeclarada.ListaDosProdutos, itens.Produtos, OrdemDaConfiguracao.ProdutosDaFase),
            Lista(fase, FaseDeclarada.ListaDasBancasRequeridas, [.. itens.Bancas.Select(static banca => (banca.Item, banca.PosicaoNoDocumento))], static bancas => OrdemDaConfiguracao.BancasDaFase(bancas)),
            Lista(fase, FaseDeclarada.ListaDosProcedimentosDeRecurso, itens.Procedimentos, ProcedimentosDeRecurso.NaOrdemDaConfiguracao),
        }.OfType<OrigemNoDocumento>();

    private static OrigemNoDocumento? Lista<T>(
        string fase,
        string lista,
        IReadOnlyList<(T Item, int PosicaoNoDocumento)> aceitos,
        Func<IEnumerable<T>, IOrderedEnumerable<T>> ordemCanonica)
        where T : class =>
        aceitos.Count == 0 ? null : OrigemNoDocumento.DaLista($"{fase}.{lista}", aceitos, ordemCanonica, []);
}
