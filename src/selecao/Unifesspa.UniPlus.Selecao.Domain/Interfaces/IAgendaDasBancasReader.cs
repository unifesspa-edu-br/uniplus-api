namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Consulta das sessões das bancas, sem as carregar para alterar.</summary>
public interface IAgendaDasBancasReader
{
    /// <summary>Uma página das sessões da banca, por início, com todas as participações de cada uma.</summary>
    Task<PaginaDaAgenda<SessaoNaAgenda>> ListarSessoesAsync(PedidoDaAgenda pedido, CancellationToken cancellationToken);

    /// <summary>Os números das inscrições informadas, por identificador.</summary>
    Task<IReadOnlyDictionary<Guid, string>> LerNumerosAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken);

    /// <summary>Uma página das convocações encaminhadas à banca que não têm sessão, por número da inscrição.</summary>
    Task<PaginaDaAgenda<ConvocacaoSemSessao>> ListarConvocacoesSemSessaoAsync(PedidoDaAgenda pedido, CancellationToken cancellationToken);

    /// <summary>As sessões em que a pessoa da inscrição tem participação vigente, por início, só com o que ela pode saber.</summary>
    Task<IReadOnlyList<SessaoDaPessoaConvocada>> ListarDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken);

    /// <summary>O registro de presença que vale em cada participação informada; a que não tem nenhum fica fora do resultado.</summary>
    Task<IReadOnlyList<PresencaNaAgenda>> ListarPresencasAsync(IReadOnlyCollection<Guid> participacaoIds, CancellationToken cancellationToken);

    /// <summary>Entre as participações informadas, as que não podem ser remarcadas pelo registro da banca. Não traz o registro.</summary>
    Task<IReadOnlyList<Guid>> ListarImpedidasDeRemarcarAsync(IReadOnlyCollection<Guid> participacaoIds, CancellationToken cancellationToken);
}

/// <param name="BancaId">A banca consultada.</param>
/// <param name="ChamadaId">A chamada escolhida; nula para todas.</param>
/// <param name="Pagina">A página pedida.</param>
public sealed record PedidoDaAgenda(Guid BancaId, Guid? ChamadaId, PaginaPedida Pagina);

public sealed record PaginaDaAgenda<T>(IReadOnlyList<T> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);
