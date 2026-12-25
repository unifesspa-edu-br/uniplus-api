namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Registra e consulta o cálculo da classificação que cada ato publicou; o registro nunca é alterado nem removido.</summary>
public interface IPublicacoesDoCalculoRepository
{
    /// <summary>Adiciona o registro à transação atual.</summary>
    void Adicionar(PublicacaoDoCalculo publicacao);

    /// <summary>O cálculo que o ato publicou, sem rastreamento; nulo quando o ato não publicou cálculo.</summary>
    Task<PublicacaoDoCalculo?> ObterDoAtoAsync(Guid atoId, CancellationToken cancellationToken = default);

    /// <summary>Entre os atos informados, os que publicaram cálculo.</summary>
    Task<IReadOnlySet<Guid>> ListarAtosComCalculoAsync(IReadOnlyCollection<Guid> atoIds, CancellationToken cancellationToken = default);
}
