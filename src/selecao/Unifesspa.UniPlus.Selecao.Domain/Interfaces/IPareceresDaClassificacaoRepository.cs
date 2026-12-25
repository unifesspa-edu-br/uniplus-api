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
    Task<IReadOnlyDictionary<Guid, ParecerVigenteDaClassificacao>> ObterVigentesAsync(
        OcorrenciaDoItemDoEdital ocorrencia, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// De cada inscrição com parecer no item e no ciclo, o que o cálculo em que o parecer que nenhum outro substituiu foi dado concluiu sobre
    /// ela. Lê todas de uma vez, sem o texto nem os itens do parecer.
    /// </summary>
    /// <param name="ocorrencia">O item do edital e o ciclo.</param>
    /// <param name="inscricaoId">A única inscrição a ler; nulo lê todas.</param>
    /// <param name="cancellationToken">Interrompe a leitura.</param>
    Task<IReadOnlyDictionary<Guid, InscricaoNoCalculo>> ListarAvaliadasAsync(
        OcorrenciaDoItemDoEdital ocorrencia, Guid? inscricaoId = null, CancellationToken cancellationToken = default);

    /// <summary>Adiciona o parecer à transação atual, com os itens dele.</summary>
    void Adicionar(ParecerDaClassificacao parecer);
}
