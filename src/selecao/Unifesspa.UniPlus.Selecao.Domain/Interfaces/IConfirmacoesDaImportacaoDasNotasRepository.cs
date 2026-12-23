namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Registra as confirmações de que a importação das notas terminou, que nunca são alteradas nem removidas.</summary>
public interface IConfirmacoesDaImportacaoDasNotasRepository
{
    /// <summary>Adiciona a confirmação à transação atual.</summary>
    void Adicionar(ConfirmacaoDaImportacaoDasNotas confirmacao);

    /// <summary>A confirmação pelo identificador; nulo quando não existe.</summary>
    Task<ConfirmacaoDaImportacaoDasNotas?> ObterAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>A confirmação mais recente da etapa, valendo ou não; nulo quando nunca houve.</summary>
    Task<ConfirmacaoDaImportacaoDasNotas?> ObterUltimaDaEtapaAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, CancellationToken cancellationToken = default);
}
