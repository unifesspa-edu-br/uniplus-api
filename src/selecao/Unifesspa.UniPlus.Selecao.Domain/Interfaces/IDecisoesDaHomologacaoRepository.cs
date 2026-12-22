namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Consulta e registra decisões da homologação.</summary>
public interface IDecisoesDaHomologacaoRepository
{
    /// <summary>Obtém as decisões vigentes das inscrições na ocorrência.</summary>
    Task<IReadOnlyDictionary<Guid, DecisaoVigenteDaInscricao>> ObterVigentesAsync(OcorrenciaDoItemDoEdital ocorrencia, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);

    /// <summary>Adiciona uma decisão à transação atual.</summary>
    void Adicionar(DecisaoDaHomologacaoDaInscricao decisao);
}
