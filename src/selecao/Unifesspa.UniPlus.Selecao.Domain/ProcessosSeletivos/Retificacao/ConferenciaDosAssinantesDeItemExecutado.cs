namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere mudanças de assinantes que atingem itens publicados.</summary>
public static class ConferenciaDosAssinantesDeItemExecutado
{
    public static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes, AndamentoDasFases andamento)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(andamento);
        return [.. alteracoes.Itens.Select(MudancaNosAssinantesDaFase.De).OfType<MudancaNosAssinantesDaFase>()
            .DistinctBy(static mudanca => mudanca.ChaveDaFase)
            .SelectMany(mudanca => ItensPublicados(mudanca, andamento))
            .DistinctBy(static item => (item.Ponteiro, item.Ato))
            .Select(static item => new FieldError(item.Ponteiro, new DomainError(RetificacaoErrorCodes.ItemExecutadoComAssinaturaAlterada,
                $"A lista de assinantes não pode mudar porque o item do ato {item.Ato} já foi publicado."),
                Identificadores: [item.Identificador]))];
    }

    internal static bool FaseTemItemPublicado(string chaveDaFase, AndamentoDasFases andamento)
    {
        ArgumentNullException.ThrowIfNull(andamento);
        return FaseDa(chaveDaFase, andamento) is FaseCronograma fase && ItensPublicadosDaFase(fase, andamento).Any();
    }

    private static FaseCronograma? FaseDa(string chaveDaFase, AndamentoDasFases andamento) =>
        andamento.FasesDaBase.FirstOrDefault(fase => fase.Chave.Valor == chaveDaFase);

    private static IEnumerable<IdentidadeDoItemDoEdital> ItensPublicadosDaFase(FaseCronograma fase, AndamentoDasFases andamento)
    {
        IEnumerable<IdentidadeDoItemDoEdital> itensDaFase = OrdemDaConfiguracao.ProdutosDaFase(fase.Produtos)
            .Select(produto => IdentidadeDoItemDoEdital.DaFase(fase, produto));
        IEnumerable<IdentidadeDoItemDoEdital> itensDasEtapas = andamento.EtapasDaBase
            .Where(etapa => andamento.FasesDaBase.FaseDaEtapa(etapa) == fase)
            .SelectMany(etapa => OrdemDaConfiguracao.ProdutosDaEtapa(etapa.Produtos).Select(produto => IdentidadeDoItemDoEdital.DaEtapa(etapa, produto)));
        return itensDaFase.Concat(itensDasEtapas).Where(andamento.Dados.ItensPublicados.Contains);
    }

    private static IEnumerable<(string Ponteiro, string Ato, IdentificadorDoItem Identificador)> ItensPublicados(MudancaNosAssinantesDaFase mudanca, AndamentoDasFases andamento) =>
        FaseDa(mudanca.ChaveDaFase, andamento) is FaseCronograma fase
            ? ItensPublicadosDaFase(fase, andamento).Select(item => (mudanca.Ponteiro, item.AtoCodigo, IdentificacaoDosItensDaCausa.IdentificadorDaFase(fase)))
            : [];
}
