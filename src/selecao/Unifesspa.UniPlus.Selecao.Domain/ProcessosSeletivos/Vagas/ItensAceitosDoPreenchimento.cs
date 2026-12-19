namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

public sealed record ItensAceitosDoPreenchimento(IReadOnlyList<ItemAceito> Ordem, bool OrdemCompleta, IReadOnlyList<LinhaAceita> Linhas, bool QuadroCompleto);
