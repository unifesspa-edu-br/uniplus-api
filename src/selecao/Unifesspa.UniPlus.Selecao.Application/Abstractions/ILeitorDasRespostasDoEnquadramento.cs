namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê das inscrições enviadas só as respostas de que depende o enquadramento da homologação: as dos dados e dos subitens
/// pedidos, informadas ou calculadas pelo sistema, com a data de referência de cada dado calculado. Decifra só essas, sem
/// arquivo, sem documento e sem consulta externa (ADR-0121, ADR-0153). Não autoriza: quem chama já decidiu a permissão
/// antes de qualquer leitura (ADR-0078).
/// </summary>
public interface ILeitorDasRespostasDoEnquadramento
{
    /// <returns>Uma leitura por inscrição pedida que existe, na ordem dos identificadores.</returns>
    Task<IReadOnlyList<RespostasLidasParaOEnquadramento>> LerAsync(
        IReadOnlyCollection<Guid> inscricaoIds, RespostasPedidas pedidas, CancellationToken cancellationToken = default);
}

/// <summary>
/// O que ler de cada inscrição: os dados do candidato, pelo código, e, de cada grupo pedido, todas as ocorrências com só os
/// subitens pedidos dele.
/// </summary>
public sealed record RespostasPedidas(IReadOnlySet<string> Dados, IReadOnlyDictionary<string, IReadOnlySet<string>> SubitensPorGrupo);

/// <summary>
/// A revisão em que a inscrição foi lida e o formulário dela só com as respostas pedidas; as demais não foram lidas e
/// não aparecem nele.
/// </summary>
public sealed record RespostasLidasParaOEnquadramento(Guid InscricaoId, int Revisao, FormularioDaInscricao Formulario);
