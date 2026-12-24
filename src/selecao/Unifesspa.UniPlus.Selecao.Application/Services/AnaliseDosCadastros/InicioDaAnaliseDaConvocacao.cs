namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Lê o período de envio das chamadas, o de cada uma e o dos formulários obrigatórios dela, e diz a partir de que dia os cadastros podem
/// ser analisados: enquanto a pessoa convocada pode mudar o que enviou, a banca que decide não assume, não recebe, não abre nem dá parecer.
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
        return zona.IsFailure
            ? Result<IReadOnlyDictionary<Guid, InicioDaAnalise>>.Failure(zona.Error!)
            : await LerNoFusoAsync(processoId, chamadaIds, zona.Value!, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyDictionary<Guid, InicioDaAnalise>>> LerNoFusoAsync(Guid processoId,
        IReadOnlyCollection<Guid> chamadaIds, TimeZoneInfo zona, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyList<ChamadaPublicadaView> publicadas = await chamadas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        VersoesDoProcessoLidas versoes = await VersoesDoProcessoLidas
            .DoProcessoAsync(processos, registroCodecs, processoId, cancellationToken).ConfigureAwait(false);
        return Inicios(chamadaIds.Distinct().Select(id => Publicada(publicadas, id)), versoes, zona, instante);
    }

    private static Result<IReadOnlyDictionary<Guid, InicioDaAnalise>> Inicios(IEnumerable<ChamadaPublicadaView> publicadas,
        VersoesDoProcessoLidas versoes, TimeZoneInfo zona, DateTimeOffset instante)
    {
        DateOnly hoje = zona.DiaCivilDe(instante);
        Dictionary<Guid, InicioDaAnalise> inicios = [];
        foreach (ChamadaPublicadaView chamada in publicadas)
        {
            Result<FormulariosDaChamada> pedidos = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada), versoes);
            if (pedidos.IsFailure)
            {
                return Result<IReadOnlyDictionary<Guid, InicioDaAnalise>>.Failure(pedidos.Error!);
            }

            inicios.Add(chamada.ChamadaId, new(zona.DiaCivilDe(pedidos.Value!.FimDoEnvio()).AddDays(1), hoje));
        }

        return Result<IReadOnlyDictionary<Guid, InicioDaAnalise>>.Success(inicios);
    }

    private static ChamadaPublicadaView Publicada(IReadOnlyList<ChamadaPublicadaView> publicadas, Guid chamadaId) =>
        publicadas.FirstOrDefault(chamada => chamada.ChamadaId == chamadaId)
            ?? throw new InvalidOperationException($"A chamada {chamadaId} do cadastro não foi encontrada entre as publicadas.");
}
