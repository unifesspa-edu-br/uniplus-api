namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Consulta na hora o vínculo ativo de graduação de quem ainda não foi convocado, para outro módulo mostrar.</summary>
public interface IConsultaDoVinculoDasInscricoes
{
    /// <summary>
    /// A situação de cada inscrição informada, sem guardar nada. Quem fica sem resposta do sistema acadêmico aparece como não
    /// verificado. A leitura decifra o CPF e não decide o acesso: quem chama já o decidiu e registrou, já sabe que o edital
    /// depende do vínculo e não tem transação aberta, porque a consulta espera outro sistema.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>> ConsultarAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);
}
