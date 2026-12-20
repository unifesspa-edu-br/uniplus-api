namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Identifica a publicação de resultado em lugar que declara a decisão de classificação.</summary>
public static class PublicacaoDoResultadoDaClassificacao
{
    public static bool JaOcorreu(AndamentoDasFases andamento)
    {
        ArgumentNullException.ThrowIfNull(andamento);
        return andamento.FasesDaBase.Where(static fase => fase.TiposDeDecisao.Contains(TipoMotivoDeDecisao.Classificacao))
                .Any(fase => fase.Produtos.Any(produto => produto.Papel is not null && andamento.Dados.ItensPublicados.Contains(IdentidadeDoItemDoEdital.DaFase(fase, produto))))
            || andamento.EtapasDaBase.Where(static etapa => etapa.TiposDeDecisao.Contains(TipoMotivoDeDecisao.Classificacao))
                .Any(etapa => etapa.Produtos.Any(produto => produto.Papel is not null && andamento.Dados.ItensPublicados.Contains(IdentidadeDoItemDoEdital.DaEtapa(etapa, produto))));
    }
}
