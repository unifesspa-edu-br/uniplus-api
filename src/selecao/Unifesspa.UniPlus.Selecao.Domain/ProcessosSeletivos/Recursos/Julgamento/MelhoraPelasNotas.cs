namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;

internal static class MelhoraPelasNotas
{
    internal static bool Apurada(PedidoDeProposta pedido, ContextoDasNotasDaProposta contexto) =>
        contexto.Avaliacoes.Any(a => pedido.Notas.Any(n => n.EdicaoCodigo == a.Edicao.Codigo) && ApuradaNaAvaliacao(pedido, a));

    private static bool ApuradaNaAvaliacao(PedidoDeProposta pedido, AvaliacaoParaProposta avaliacao)
    {
        List<AreaDaAvaliacao> areas = [.. pedido.Notas.Where(n => n.EdicaoCodigo == avaliacao.Edicao.Codigo)
            .Select(n => new AreaDaAvaliacao(n.AreaCodigo!, n.Nota!.Value, n.Situacao!.Value))];
        return ReapuracaoDaNotaDoEnem.Apurar(avaliacao.Preliminar, avaliacao.Vigente, areas, avaliacao.Pesos,
            avaliacao.TodasAsLinhasEliminadasNoCurso).Situacao == SituacaoDaReapuracaoDoEnem.Apurada;
    }
}
