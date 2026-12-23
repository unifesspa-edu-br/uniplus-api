namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As respostas do sistema acadêmico sobre o vínculo ativo de graduação, uma por inscrição e chamada. A primeira resposta
/// guardada vale para a chamada inteira e não muda. Só se guarda resposta obtida: sem registro, o vínculo não foi verificado.
/// </summary>
public interface IConsultasDeVinculoRepository
{
    /// <summary>As respostas guardadas das inscrições informadas; a inscrição sem resposta não aparece.</summary>
    Task<IReadOnlyDictionary<Guid, VinculoVerificado>> ObterAsync(
        ChamadaDaVerificacao chamada, IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken);

    /// <summary>
    /// Guarda as respostas numa só instrução, sem depender de outra gravação. Quando dois pedidos chegam juntos, fica a do
    /// primeiro.
    /// </summary>
    /// <param name="chamada">A chamada para a qual se verificou.</param>
    /// <param name="possuiVinculo">Por inscrição, se a pessoa tem vínculo ativo.</param>
    /// <param name="consultadaEm">Quando o sistema acadêmico respondeu.</param>
    /// <param name="cancellationToken">O token de cancelamento.</param>
    /// <returns>O que ficou guardado, que pode ser a resposta de outro pedido.</returns>
    Task<IReadOnlyDictionary<Guid, VinculoVerificado>> GuardarAsync(
        ChamadaDaVerificacao chamada, IReadOnlyDictionary<Guid, bool> possuiVinculo, DateTimeOffset consultadaEm,
        CancellationToken cancellationToken);
}
