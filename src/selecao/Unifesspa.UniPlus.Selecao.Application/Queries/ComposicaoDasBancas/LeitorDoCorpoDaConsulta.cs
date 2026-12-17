namespace Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

/// <summary>
/// Lê o corpo da requisição no momento em que é chamado. Quem o monta não consome o corpo antes disso, e quem o chama o faz
/// no máximo uma vez, depois da decisão de acesso. A leitura que passa do limite do corpo falha com a mesma recusa que o
/// servidor daria, sem guardar o excesso.
/// </summary>
/// <param name="cancellationToken">O cancelamento da requisição.</param>
/// <returns>Os bytes do corpo como chegaram; vazio quando a requisição não traz corpo.</returns>
public delegate Task<ReadOnlyMemory<byte>> LeitorDoCorpoDaConsulta(CancellationToken cancellationToken);
