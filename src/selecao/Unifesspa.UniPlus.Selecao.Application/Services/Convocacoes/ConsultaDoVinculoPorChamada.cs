namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Domain.ValueObjects;

/// <summary>
/// Consulta o vínculo ativo de graduação de pessoas de uma chamada e guarda a resposta. O CPF vem sempre da inscrição, nunca de
/// quem pede, e não fica guardado com a resposta.
/// </summary>
/// <remarks>
/// A consulta espera outro sistema: quem chama não pode ter transação aberta, para não segurar conexão do banco nessa espera.
/// </remarks>
public sealed class ConsultaDoVinculoPorChamada(
    ConsultaAoSistemaAcademico academico, IConsultasDeVinculoRepository guardadas, TimeProvider relogio)
{
    /// <summary>Quantidade máxima de inscrições verificadas por pedido.</summary>
    public const int MaximoPorGrupo = ConsultaAoSistemaAcademico.MaximoPorGrupo;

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

        IReadOnlyDictionary<Cpf, bool> possui = await academico
            .ConsultarAsync(cpfPorInscricao.Values, cancellationToken).ConfigureAwait(false);
        return await GuardarAsync(chamada, cpfPorInscricao, possui, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Verifica um grupo, diminuindo-o quando a resposta é inesperada.</summary>
    public async Task<IReadOnlyDictionary<Guid, VinculoVerificado>> VerificarComReducaoAsync(
        ChamadaDaVerificacao chamada, IReadOnlyDictionary<Guid, Cpf> cpfPorInscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chamada);
        ArgumentNullException.ThrowIfNull(cpfPorInscricao);
        IReadOnlyDictionary<Cpf, bool> possui = await academico
            .ConsultarGrupoComReducaoAsync(cpfPorInscricao.Values.ToArray(), cancellationToken).ConfigureAwait(false);
        return await GuardarAsync(chamada, cpfPorInscricao, possui, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyDictionary<Guid, VinculoVerificado>> GuardarAsync(ChamadaDaVerificacao chamada,
        IReadOnlyDictionary<Guid, Cpf> cpfPorInscricao, IReadOnlyDictionary<Cpf, bool> possui, CancellationToken cancellationToken)
    {
        Dictionary<Guid, bool> respondidas = cpfPorInscricao.Where(p => possui.ContainsKey(p.Value))
            .ToDictionary(static p => p.Key, p => possui[p.Value]);
        return respondidas.Count > 0
            ? await guardadas.GuardarAsync(chamada, respondidas, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false)
            : await guardadas.ObterAsync(chamada, [.. cpfPorInscricao.Keys], cancellationToken).ConfigureAwait(false);
    }
}
