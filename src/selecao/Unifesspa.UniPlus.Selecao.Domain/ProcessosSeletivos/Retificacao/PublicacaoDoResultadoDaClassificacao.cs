namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Identifica a publicação de resultado em lugar que declara a decisão de classificação.</summary>
public static class PublicacaoDoResultadoDaClassificacao
{
    /// <summary>Se o item é um resultado, preliminar ou definitivo, de fase que decide a classificação.</summary>
    internal static bool Decide(FaseCronograma fase, ProdutoDaFase produto) =>
        produto.Papel is not null && fase.TiposDeDecisao.Contains(TipoMotivoDeDecisao.Classificacao);

    /// <summary>Se o item é um resultado, preliminar ou definitivo, de etapa que decide a classificação.</summary>
    internal static bool Decide(EtapaProcesso etapa, ProdutoDaEtapa produto) =>
        produto.Papel is not null && etapa.TiposDeDecisao.Contains(TipoMotivoDeDecisao.Classificacao);

    public static bool JaOcorreu(AndamentoDasFases andamento)
    {
        ArgumentNullException.ThrowIfNull(andamento);
        return andamento.FasesDaBase
                .Any(fase => fase.Produtos.Any(produto => Decide(fase, produto) && andamento.Dados.ItensPublicados.Contains(IdentidadeDoItemDoEdital.DaFase(fase, produto))))
            || andamento.EtapasDaBase
                .Any(etapa => etapa.Produtos.Any(produto => Decide(etapa, produto) && andamento.Dados.ItensPublicados.Contains(IdentidadeDoItemDoEdital.DaEtapa(etapa, produto))));
    }
}
