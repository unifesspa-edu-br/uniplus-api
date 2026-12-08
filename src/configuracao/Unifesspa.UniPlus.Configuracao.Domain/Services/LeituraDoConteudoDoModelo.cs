namespace Unifesspa.UniPlus.Configuracao.Domain.Services;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>O conteúdo reconhecido para a conferência da estrutura e do grafo.</summary>
public sealed record LeituraDoConteudoDoModelo(
    bool PorInteiro, IReadOnlyList<PaginaLidaNaEstrutura>? PaginasDoPedido, IReadOnlyList<int> PosicoesDasPaginasLidas,
    IReadOnlyList<bool> ImpedimentosDosItens, IReadOnlyList<int> PosicoesDosItensLidos)
{
    public PaginasNaoMontadas NaoMontadas
    {
        get
        {
            if (PaginasDoPedido is null)
            {
                return new([], true);
            }

            PaginaLidaNaEstrutura[] naoLidas = [.. PaginasDoPedido.Where((p, i) => !PosicoesDasPaginasLidas.Contains(i) || p.Codigo is null)];
            return new(naoLidas.Select(static p => p.Codigo).OfType<string>(), naoLidas.Any(static p => p.Codigo is null));
        }
    }

    public static LeituraDoConteudoDoModelo Inteira(ConteudoDoModelo? conteudo)
    {
        IReadOnlyList<PaginaDoModelo> paginas = conteudo?.Paginas ?? [];
        IReadOnlyList<ItemDoModelo> itens = conteudo?.Itens ?? [];
        return new(true, [.. paginas.Select(static p => PaginaLidaNaEstrutura.DaEntrada(p.Codigo, p.Ordem, p.Tipo, p.Bloco))],
            [.. Enumerable.Range(0, paginas.Count)], [.. itens.Select(static i => i.Regras.Impedimento is not null)],
            [.. Enumerable.Range(0, itens.Count)]);
    }
}
