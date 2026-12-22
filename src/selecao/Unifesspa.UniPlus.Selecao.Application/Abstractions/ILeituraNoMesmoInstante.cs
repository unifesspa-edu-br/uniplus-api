namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Faz várias leituras do banco como se fossem uma só: o que outra pessoa gravar entre elas não aparece em nenhuma. Não trava nada.
/// </summary>
/// <remarks>
/// Só para leitura, fora de transação e sem enviar mensagem dentro do bloco. Com uma transação já aberta, lança exceção: aproveitá-la
/// perderia a garantia sem aviso.
/// </remarks>
public interface ILeituraNoMesmoInstante
{
    Task<T> LerAsync<T>(Func<CancellationToken, Task<T>> leitura, CancellationToken cancellationToken);
}
