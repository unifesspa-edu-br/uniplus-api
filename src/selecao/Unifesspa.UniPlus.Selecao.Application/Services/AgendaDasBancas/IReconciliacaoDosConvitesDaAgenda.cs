namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Contrato interno da agenda para o reconciliador de convites de Seleção.</summary>
public interface IReconciliacaoDosConvitesDaAgenda
{
    /// <summary>
    /// Lista as sessões por vídeo ainda vigentes, as que já têm revisão e as conhecidas pelo consumidor.
    /// Com a transação aberta, trava a banca e as sessões candidatas antes de reler seus dados.
    /// O consumidor lê a composição e confere a pendência da banca depois deste passo, na mesma transação.
    /// A situação SemParticipantes sinaliza a retirada dos convites. Encerrada indica que o período acabou.
    /// </summary>
    Task<IReadOnlyList<SessaoParaReconciliarConvites>> ListarSobTravaAsync(
        Guid processoId, Guid bancaId, IReadOnlyCollection<Guid> sessoesConhecidas, CancellationToken cancellationToken);

    /// <summary>Geração gravada no escopo informado. Zero indica que ainda não há revisão para essa finalidade.</summary>
    Task<long> ObterRevisaoAsync(Guid processoId, Guid bancaId, Guid sessaoId, FinalidadeDosConvitesDaSessao finalidade,
        CancellationToken cancellationToken);

    /// <summary>
    /// Atualiza sob as travas da agenda. A expectativa inicial é zero. Devolve a geração desejada, inclusive ao repetir o estado vigente
    /// com a expectativa atual, ou nulo se o escopo, os dados da sessão ou as revisões não conferirem.
    /// O consumidor mantém uma revisão crescente dos convidados por finalidade, incluindo mudanças de composição e endereço,
    /// e salva a geração desejada na mesma transação da pendência da banca.
    /// </summary>
    Task<long?> AtualizarRevisaoAsync(Guid processoId, Guid bancaId, RevisaoDeConvitesPedida pedido, CancellationToken cancellationToken);
}
