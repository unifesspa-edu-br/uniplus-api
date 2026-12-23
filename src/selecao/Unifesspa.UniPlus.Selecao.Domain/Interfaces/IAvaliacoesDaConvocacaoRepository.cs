namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>As avaliações que cada banca faz das convocações que recebeu e o histórico de quem ficou com cada uma.</summary>
public interface IAvaliacoesDaConvocacaoRepository
{
    /// <summary>
    /// Bloqueia a avaliação até o fim da transação, se ela for da banca: de quem disputa o mesmo cadastro, o segundo espera o primeiro.
    /// </summary>
    Task TravarAsync(Guid avaliacaoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>O cadastro para alterar, ou nulo quando ele não existe ou é de outra banca.</summary>
    Task<CadastroNaBanca?> ObterNaBancaAsync(Guid avaliacaoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>Quantos cadastros estão com a designação.</summary>
    Task<int> ContarDaDesignacaoAsync(Guid designacaoId, CancellationToken cancellationToken);

    /// <summary>Inclui o registro do histórico na transação atual, sem confirmá-la.</summary>
    void Adicionar(AtribuicaoDaAvaliacao atribuicao);
}
