namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Conta decisões de recurso com nota ainda não processadas.</summary>
public interface ILeitorDasCorrecoesDoRecurso
{
    /// <summary>
    /// Quantas decisões com nota ainda não foram processadas, sejam favoráveis ou desfavoráveis. Só a quantidade: não identifica pessoa nem recurso.
    /// </summary>
    /// <remarks>Lê o banco na transação de quem chama e não trava: quem grava com base na resposta trava o processo antes.</remarks>
    Task<int> ContarPorAplicarAsync(Guid processoSeletivoId, CancellationToken cancellationToken);

    /// <summary>Lista as decisões por aplicar, da mais antiga para a mais recente.</summary>
    Task<PaginaDasDecisoesPorAplicar> ListarPorAplicarAsync(Guid processoSeletivoId, PedidoDaPaginaEmMemoria pagina, CancellationToken cancellationToken);
}

/// <summary>Identificação e instante de uma decisão por aplicar.</summary>
public sealed record DecisaoPorAplicar(Guid DecisaoId, Guid JulgamentoId, DateTimeOffset DecididaEm);

/// <summary>Página de decisões por aplicar.</summary>
public sealed record PaginaDasDecisoesPorAplicar(IReadOnlyList<DecisaoPorAplicar> Itens,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);
