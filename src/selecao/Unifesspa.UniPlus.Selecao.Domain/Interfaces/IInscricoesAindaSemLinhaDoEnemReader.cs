namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>Consulta as inscrições que ainda não apareceram em arquivos da edição.</summary>
public interface IInscricoesAindaSemLinhaDoEnemReader
{
    Task<PaginaDeInscricoesAindaSemLinha> ListarAsync(
        PedidoDeInscricoesAindaSemLinha pedido, CancellationToken cancellationToken = default);
}

public sealed record PedidoDeInscricoesAindaSemLinha(
    Guid ProcessoSeletivoId, Guid EtapaProcessoId, string EdicaoCodigo, Guid? DepoisDoId,
    int Limite, PaginationDirection Direcao, bool IncluirTotal);

public sealed record PaginaDeInscricoesAindaSemLinha(
    IReadOnlyList<Guid> InscricaoIds, bool HaAnterior, bool HaProxima, int? Total);
