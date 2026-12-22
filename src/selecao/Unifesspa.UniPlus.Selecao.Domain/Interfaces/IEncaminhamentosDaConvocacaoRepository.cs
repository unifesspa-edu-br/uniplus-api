namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Registra as convocações que foram às bancas e a avaliação de cada uma.</summary>
public interface IEncaminhamentosDaConvocacaoRepository
{
    /// <summary>Inclui o encaminhamento e a avaliação dele na transação atual, sem confirmá-la.</summary>
    Task AdicionarAsync(EncaminhamentoDaConvocacao encaminhamento, AvaliacaoDaConvocacao avaliacao, CancellationToken cancellationToken = default);
}
