namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// Lê o período de envio das chamadas, o de cada uma e o dos formulários obrigatórios dela, e diz o primeiro dia depois do envio: é a partir
/// dele que a banca pode se reunir e que os cadastros podem ser analisados. Enquanto a pessoa convocada pode mudar o que enviou, a banca que
/// decide não assume, não recebe, não abre nem dá parecer.
/// </summary>
public sealed class InicioDaAnaliseDaConvocacao(IChamadasPublicadasReader chamadas, IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope registroCodecs, IResolvedorFusoInstitucional fuso)
{
    /// <summary>O início de uma chamada só, com as mesmas falhas da leitura de várias.</summary>
    internal async Task<Result<InicioDaAnalise>> LerDaChamadaAsync(
        Guid processoId, Guid chamadaId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<Guid, InicioDaAnalise>> lidos = await LerDasChamadasAsync(
            processoId, [chamadaId], instante, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<InicioDaAnalise>.Failure(lidos.Error!)
            : Result<InicioDaAnalise>.Success(lidos.Value![chamadaId]);
    }

    /// <summary>
    /// O início da análise de cada chamada informada. Falha quando a versão de uma delas ou o fuso não podem ser lidos: nunca se libera a
    /// análise sem saber o prazo.
    /// </summary>
    internal async Task<Result<IReadOnlyDictionary<Guid, InicioDaAnalise>>> LerDasChamadasAsync(
        Guid processoId, IReadOnlyCollection<Guid> chamadaIds, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (chamadaIds.Count == 0)
        {
            return Result<IReadOnlyDictionary<Guid, InicioDaAnalise>>.Success(new Dictionary<Guid, InicioDaAnalise>());
        }

        Result<TimeZoneInfo> zona = fuso.Resolver();
        return zona.IsSuccess
            ? Inicios(await DepoisDoEnvioAsync(processoId, chamadaIds, zona.Value!, cancellationToken).ConfigureAwait(false),
                zona.Value!.DiaCivilDe(instante))
            : Result<IReadOnlyDictionary<Guid, InicioDaAnalise>>.Failure(zona.Error!);
    }

    /// <summary>
    /// O primeiro dia depois do envio de cada chamada informada. Falha quando a versão de uma delas ou o fuso não podem ser lidos: nunca se
    /// presume o prazo.
    /// </summary>
    internal async Task<Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>>> LerPrimeirosDiasAsync(
        Guid processoId, IReadOnlyCollection<Guid> chamadaIds, CancellationToken cancellationToken)
    {
        if (chamadaIds.Count == 0)
        {
            return Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>>.Success(new Dictionary<Guid, PrimeiroDiaPermitido>());
        }

        Result<TimeZoneInfo> zona = fuso.Resolver();
        return zona.IsSuccess
            ? await DepoisDoEnvioAsync(processoId, chamadaIds, zona.Value!, cancellationToken).ConfigureAwait(false)
            : Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>>.Failure(zona.Error!);
    }

    private async Task<Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>>> DepoisDoEnvioAsync(
        Guid processoId, IReadOnlyCollection<Guid> chamadaIds, TimeZoneInfo zona, CancellationToken cancellationToken)
    {
        IReadOnlyList<ChamadaPublicadaView> publicadas = await chamadas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        VersoesDoProcessoLidas versoes = await VersoesDoProcessoLidas
            .DoProcessoAsync(processos, registroCodecs, processoId, cancellationToken).ConfigureAwait(false);
        return PrimeirosDias(chamadaIds.Distinct().Select(id => Publicada(publicadas, id)), versoes, zona);
    }

    private static Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>> PrimeirosDias(
        IEnumerable<ChamadaPublicadaView> publicadas, VersoesDoProcessoLidas versoes, TimeZoneInfo zona)
    {
        Dictionary<Guid, PrimeiroDiaPermitido> dias = [];
        foreach (ChamadaPublicadaView chamada in publicadas)
        {
            Result<FormulariosDaChamada> pedidos = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada), versoes);
            if (pedidos.IsFailure)
            {
                return Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>>.Failure(pedidos.Error!);
            }

            dias.Add(chamada.ChamadaId, PrimeiroDiaPermitido.DepoisDoEnvio(pedidos.Value!.FimDoEnvio(), zona));
        }

        return Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>>.Success(dias);
    }

    private static Result<IReadOnlyDictionary<Guid, InicioDaAnalise>> Inicios(
        Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>> dias, DateOnly hoje) => dias.IsSuccess
        ? Result<IReadOnlyDictionary<Guid, InicioDaAnalise>>.Success(
            dias.Value!.ToDictionary(static daChamada => daChamada.Key, daChamada => new InicioDaAnalise(daChamada.Value.Dia, hoje)))
        : Result<IReadOnlyDictionary<Guid, InicioDaAnalise>>.Failure(dias.Error!);

    private static ChamadaPublicadaView Publicada(IReadOnlyList<ChamadaPublicadaView> publicadas, Guid chamadaId) =>
        publicadas.FirstOrDefault(chamada => chamada.ChamadaId == chamadaId)
            ?? throw new InvalidOperationException($"A chamada {chamadaId} não foi encontrada entre as publicadas.");
}
