namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;

internal sealed record ProdutoPrevistoNoLugar(
    Guid Id,
    string AtoCodigo,
    string? BancaResponsavelChave,
    IReadOnlyList<string> BancasQuePublicamChaves,
    PapelDaPublicacaoPrevista? Papel,
    string Caminho);

internal static class ProdutosPrevistosNoLugar
{
    internal static IEnumerable<ProdutoPrevistoNoLugar> DaFase(FaseCronograma fase, int indice, OrigemNoDocumento origem) =>
        DosProdutos(OrdemDaConfiguracao.ProdutosDaFase(fase.Produtos), $"fases[{indice}].produtos", origem);

    internal static IEnumerable<ProdutoPrevistoNoLugar> DaEtapa(EtapaProcesso etapa, int indice, OrigemNoDocumento origem) =>
        DosProdutos(OrdemDaConfiguracao.ProdutosDaEtapa(etapa.Produtos), $"etapas[{indice}].produtos", origem);

    private static IEnumerable<ProdutoPrevistoNoLugar> DosProdutos<T>(IEnumerable<T> produtos, string caminho, OrigemNoDocumento origem)
        where T : IProdutoPublicado =>
        produtos.Select((produto, posicao) => (produto, posicao))
            .OrderBy(par => origem.TemPosicaoDeOrigem(caminho, par.posicao) ? 0 : 1)
            .ThenBy(par => origem.TemPosicaoDeOrigem(caminho, par.posicao) ? origem.PosicaoDeOrigem(caminho, par.posicao) : par.posicao)
            .Select(par => new ProdutoPrevistoNoLugar(par.produto.Id, par.produto.AtoCodigo, par.produto.BancaResponsavelChave,
                [.. par.produto.ChavesDasBancasQuePublicam.Select(static chave => chave.Valor)], par.produto.Papel, $"{caminho}[{par.posicao}]"));
}
