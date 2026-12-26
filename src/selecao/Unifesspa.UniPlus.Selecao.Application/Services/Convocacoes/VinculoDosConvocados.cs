namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Contracts;

using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>
/// O vínculo dos convocados de uma chamada publicada. Se ele se aplica depende só da versão fixada e dos formulários obrigatórios da
/// fase, e por isso é igual para a chamada inteira.
/// </summary>
public sealed class VinculoDosConvocados(IChamadasPublicadasReader chamadas, IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope registroCodecs, IConsultasDeVinculoRepository guardadas) : IVinculoDosConvocados
{
    public async Task<Result<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>>> LerAsync(
        Guid processoSeletivoId, Guid chamadaId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);

        ChamadaPublicadaView chamada = (await chamadas.DoProcessoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false))
            .FirstOrDefault(publicada => publicada.ChamadaId == chamadaId)
            ?? throw new InvalidOperationException($"A chamada {chamadaId} não foi encontrada entre as publicadas do processo.");
        Result<bool> seAplica = await SeAplicaAsync(processos, registroCodecs, processoSeletivoId, chamada, cancellationToken).ConfigureAwait(false);
        return seAplica.IsFailure
            ? Result<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>>.Failure(seAplica.Error!)
            : Result<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>>.Success(
                await SituacoesAsync(chamada, seAplica.Value, inscricaoIds, cancellationToken).ConfigureAwait(false));
    }

    internal static async Task<Result<bool>> SeAplicaAsync(IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope registroCodecs,
        Guid processoSeletivoId, ChamadaPublicadaView chamada, CancellationToken cancellationToken)
    {
        VersoesDoProcessoLidas versoes = await VersoesDoProcessoLidas
            .DoProcessoAsync(processos, registroCodecs, processoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<FormulariosDaChamada> pedidos = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada), versoes);
        return pedidos.IsFailure
            ? Result<bool>.Failure(pedidos.Error!)
            : Result<bool>.Success(pedidos.Value!.Versao.QueDependemDoVinculo(pedidos.Value.Formularios).Count > 0);
    }

    private async Task<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>> SituacoesAsync(
        ChamadaPublicadaView chamada, bool seAplica, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, VinculoVerificado> respostas = seAplica
            ? await guardadas.ObterAsync(new(chamada.FaseChave, chamada.Numero), inscricaoIds, cancellationToken).ConfigureAwait(false)
            : new Dictionary<Guid, VinculoVerificado>();
        return inscricaoIds.Distinct().ToDictionary(static id => id,
            id => new VinculoNaConvocacao(seAplica, respostas.GetValueOrDefault(id)).Situacao);
    }
}
