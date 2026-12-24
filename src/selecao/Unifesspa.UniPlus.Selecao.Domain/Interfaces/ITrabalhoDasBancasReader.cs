namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>
/// Lê os períodos de trabalho das bancas e a duração da entrevista, informados pela unidade. Não decide permissão nem diz se a
/// banca foi encerrada ou se já pode receber pessoas.
/// </summary>
public interface ITrabalhoDasBancasReader
{
    /// <summary>
    /// Lê sem rastreamento, na transação de quem chama, e consulta o banco duas vezes qualquer que seja a quantidade de bancas.
    /// O resultado tem uma entrada para cada banca pedida.
    /// </summary>
    Task<TrabalhoDasBancas> ObterAsync(PedidoDoTrabalhoDasBancas pedido, CancellationToken cancellationToken);
}
