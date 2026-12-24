namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Registra o que sustenta o resultado de cada avaliação na publicação do preliminar da chamada.</summary>
public interface IResultadosDasAvaliacoesRepository
{
    /// <summary>Adiciona os resultados à transação atual, a mesma que grava o ato.</summary>
    void AdicionarVarios(IReadOnlyCollection<ResultadoDaAvaliacao> resultados);
}
