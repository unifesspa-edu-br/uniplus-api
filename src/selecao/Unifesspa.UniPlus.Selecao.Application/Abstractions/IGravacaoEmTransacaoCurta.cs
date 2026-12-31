namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Grava uma operação numa transação própria e curta. Quando uma trava está ocupada, espera e tenta de novo.
/// </summary>
public interface IGravacaoEmTransacaoCurta
{
    /// <summary>
    /// Executa a operação, salva as alterações dela e confirma a transação. Enquanto a trava estiver ocupada, tenta até o cancelamento: é
    /// quem chama que limita a espera.
    /// </summary>
    /// <param name="operacao">
    /// O que ler, travar e alterar. Pode ser executada mais de uma vez, e nenhuma tentativa encontra o que a anterior leu ou alterou. Não
    /// salva nem confirma.
    /// </param>
    Task ExecutarAsync(Func<CancellationToken, Task> operacao, CancellationToken cancellationToken);
}
