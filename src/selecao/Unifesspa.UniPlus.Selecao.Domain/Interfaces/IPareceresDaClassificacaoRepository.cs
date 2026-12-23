namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Consulta e registra os pareceres da banca sobre a classificação, que nunca são alterados nem removidos.</summary>
public interface IPareceresDaClassificacaoRepository
{
    /// <summary>
    /// Os pareceres das inscrições no item e no ciclo que nenhum outro substituiu, com os itens do edital descumpridos. Inclui os que
    /// foram dados em cálculos anteriores.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, ParecerVigente>> ObterVigentesAsync(
        OcorrenciaDoItemDoEdital ocorrencia, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);

    /// <summary>Adiciona o parecer à transação atual, com os itens dele.</summary>
    void Adicionar(ParecerDaClassificacao parecer);
}
