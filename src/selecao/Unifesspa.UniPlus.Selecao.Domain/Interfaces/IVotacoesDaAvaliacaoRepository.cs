namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>Os votos e as votações encerradas das bancas em cada avaliação. Só recebem inclusão.</summary>
public interface IVotacoesDaAvaliacaoRepository
{
    /// <summary>
    /// Todos os votos da avaliação, inclusive os substituídos, e as votações encerradas, decifrados, com a indicação das que
    /// tiveram a decisão devolvida; falha se algum conteúdo não puder ser decifrado. A avaliação sem voto devolve a coleção vazia.
    /// </summary>
    Task<VotacoesDaAvaliacao> ObterAsync(Guid avaliacaoId, CancellationToken cancellationToken);

    /// <summary>
    /// As votações de várias avaliações de uma vez, com os votos sem decifrar: servem para saber quantos contam e quem votou,
    /// nunca o sentido. Toda avaliação pedida vem, sem voto quando ninguém votou, e com as devolvidas, como em <see cref="ObterAsync"/>.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, VotacoesDaAvaliacao>> ListarParaContarAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken);

    /// <summary>Inclui os registros do voto e a votação que ele encerrou na transação atual, sem confirmá-la.</summary>
    Task AdicionarAsync(VotoRegistrado registrado, CancellationToken cancellationToken);

    /// <summary>Cifra o resultado e inclui a votação encerrada na transação atual, sem confirmá-la.</summary>
    Task AdicionarAsync(VotacaoDaAvaliacao votacao, CancellationToken cancellationToken);
}
