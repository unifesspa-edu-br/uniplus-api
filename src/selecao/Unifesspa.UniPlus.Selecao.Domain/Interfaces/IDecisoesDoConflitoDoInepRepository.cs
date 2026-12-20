namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Consulta e registra decisões de conflitos do retorno do Inep.</summary>
public interface IDecisoesDoConflitoDoInepRepository
{
    /// <summary>Obtém a decisão vigente e a avaliação que a fundamenta.</summary>
    Task<(DecisaoDoConflitoDoInep Decisao, AvaliacaoDoConflito Avaliacao)?> ObterVigenteAsync(
        Guid ocorrenciaId, Guid ofertaCursoId, CancellationToken cancellationToken = default);

    /// <summary>Adiciona a avaliação à transação atual.</summary>
    void AdicionarAvaliacao(AvaliacaoDoConflito avaliacao);

    /// <summary>Adiciona uma decisão à transação atual.</summary>
    void Adicionar(DecisaoDoConflitoDoInep decisao);
}
