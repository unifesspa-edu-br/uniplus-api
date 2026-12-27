namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Conta decisões de recurso com nota ainda não processadas.</summary>
public interface ILeitorDasCorrecoesDoRecurso
{
    /// <summary>
    /// Quantas decisões com nota ainda não foram processadas, sejam favoráveis ou desfavoráveis. Só a quantidade: não identifica pessoa nem recurso.
    /// </summary>
    /// <remarks>Lê o banco na transação de quem chama e não trava: quem grava com base na resposta trava o processo antes.</remarks>
    Task<int> ContarPorAplicarAsync(Guid processoSeletivoId, CancellationToken cancellationToken);
}
