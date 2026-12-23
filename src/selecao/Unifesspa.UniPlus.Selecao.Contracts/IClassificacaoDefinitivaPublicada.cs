namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O resultado definitivo publicado de um processo, para quem convoca a partir dele em outro módulo.</summary>
public interface IClassificacaoDefinitivaPublicada
{
    /// <summary>O resultado definitivo publicado, ou por que não há de onde convocar.</summary>
    Task<DefinitivoPublicado> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Os códigos das modalidades em que cada pessoa concorria no curso quando o cálculo do resultado foi feito, na opção de
    /// curso correspondente. O que a pessoa enviou depois do cálculo não conta. É dado sensível: quem chama já decidiu e
    /// registrou o acesso. A inscrição que o resultado não tem no curso não aparece.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ModalidadesConcorridasAsync(
        Guid processoSeletivoId,
        Guid ofertaCursoId,
        IReadOnlyCollection<Guid> inscricaoIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Se cada pessoa tinha pedido o FADA quando o cálculo do resultado foi feito: a resposta, de sim ou não, ao dado que a
    /// versão do edital cita para decidir quem o recebe. O que a pessoa enviou depois do cálculo não conta, e quem não
    /// respondeu não pediu. É dado pessoal: quem chama já decidiu e registrou o acesso. A inscrição que o resultado não tem
    /// não aparece.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, bool>> SolicitacoesDoFadaAsync(
        Guid processoSeletivoId,
        string dadoDeElegibilidade,
        IReadOnlyCollection<Guid> inscricaoIds,
        CancellationToken cancellationToken = default);
}
