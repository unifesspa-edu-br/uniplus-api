namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public interface IConfirmacaoDoEmailDaBancaRepository
{
    /// <summary>Lista as confirmações de endereço da convocação.</summary>
    Task<IReadOnlyList<ConfirmacaoDoEmailDaBanca>> ListarDaConvocacaoAsync(
        Guid convocacaoId, CancellationToken cancellationToken = default);

    Task AdicionarAsync(ConfirmacaoDoEmailDaBanca confirmacao, CancellationToken cancellationToken = default);

    /// <summary>Apaga o resumo dos códigos vencidos até o instante dado; a linha fica. Devolve quantos apagou.</summary>
    Task<int> ApagarResumosVencidosAsync(DateTimeOffset agora, CancellationToken cancellationToken = default);
}
