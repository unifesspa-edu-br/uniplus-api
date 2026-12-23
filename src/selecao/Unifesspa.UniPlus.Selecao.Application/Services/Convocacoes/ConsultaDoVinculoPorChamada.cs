namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Domain.ValueObjects;

/// <summary>
/// Consulta o vínculo ativo de graduação de pessoas de uma chamada e guarda a resposta. É o único caminho da Seleção até a
/// consulta ao sistema acadêmico. O CPF vem sempre da inscrição, nunca de quem pede, e não fica guardado com a resposta.
/// </summary>
/// <remarks>
/// A consulta espera outro sistema: quem chama não pode ter transação aberta, para não segurar conexão do banco nessa espera.
/// </remarks>
public sealed class ConsultaDoVinculoPorChamada(
    IConsultaDoVinculoAtivo consulta, IConsultasDeVinculoRepository guardadas, TimeProvider relogio)
{
    /// <param name="chamada">A chamada para a qual se verifica.</param>
    /// <param name="cpfPorInscricao">O CPF do titular de cada inscrição ainda sem resposta guardada.</param>
    /// <param name="cancellationToken">O token de cancelamento.</param>
    /// <returns>
    /// O que ficou guardado. Quando o sistema acadêmico não responde nada se grava, e só volta o que outro pedido guardou durante a
    /// espera.
    /// </returns>
    public async Task<IReadOnlyDictionary<Guid, VinculoVerificado>> VerificarAsync(
        ChamadaDaVerificacao chamada, IReadOnlyDictionary<Guid, Cpf> cpfPorInscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chamada);
        ArgumentNullException.ThrowIfNull(cpfPorInscricao);

        ResultadoDaConsultaDoVinculo resposta = await consulta
            .ConsultarAsync([.. cpfPorInscricao.Values], cancellationToken).ConfigureAwait(false);
        return resposta is VinculosObtidos { PossuiVinculoAtivo: var possui }
            ? await guardadas.GuardarAsync(chamada, cpfPorInscricao.ToDictionary(static p => p.Key, p => possui[p.Value]),
                relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false)
            : await guardadas.ObterAsync(chamada, [.. cpfPorInscricao.Keys], cancellationToken).ConfigureAwait(false);
    }
}
