namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>As avaliações que cada banca faz das convocações que recebeu e o histórico de quem ficou com cada uma.</summary>
public interface IAvaliacoesDaConvocacaoRepository
{
    /// <summary>
    /// Bloqueia a avaliação até o fim da transação, se ela for da banca: de quem disputa o mesmo cadastro, o segundo espera o primeiro.
    /// </summary>
    Task TravarAsync(Guid avaliacaoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>Bloqueia até o fim da transação as avaliações que forem da banca, sempre na ordem do identificador.</summary>
    Task TravarAsync(IReadOnlyCollection<Guid> avaliacaoIds, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>
    /// A atribuição que vale para cada avaliação da banca, nula na que ninguém recebeu, sem carregar a avaliação para alterar. A que não
    /// existe ou é de outra banca fica fora do resultado.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, Guid?>> ObterAtribuicoesVigentesAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>Os cadastros para alterar, sem os que não existem ou são de outra banca.</summary>
    Task<IReadOnlyList<CadastroNaBanca>> ListarNaBancaAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>O cadastro para alterar, ou nulo quando ele não existe ou é de outra banca.</summary>
    Task<CadastroNaBanca?> ObterNaBancaAsync(Guid avaliacaoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>O que a banca recebeu da inscrição no processo, um cadastro por convocação; vazio quando ela não tem cadastro na banca.</summary>
    Task<IReadOnlyList<CadastroDaInscricao>> ListarDaInscricaoAsync(
        Guid processoSeletivoId, Guid bancaId, Guid inscricaoId, CancellationToken cancellationToken);

    /// <summary>Quantos cadastros em análise estão com a designação. O que já tem parecer vigente não conta.</summary>
    Task<int> ContarDaDesignacaoAsync(Guid designacaoId, CancellationToken cancellationToken);

    /// <summary>Inclui o registro do histórico na transação atual, sem confirmá-la.</summary>
    void Adicionar(AtribuicaoDaAvaliacao atribuicao);
}
