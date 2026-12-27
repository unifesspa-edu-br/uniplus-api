namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record BancasReunidas(
    BancasDoRecurso? DaChamada, IReadOnlyList<Guid> Possiveis,
    IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> Prazos, IReadOnlySet<Guid> Encerradas);

/// <summary>Reúne e bloqueia as bancas antes de conferir o destino do recurso.</summary>
public sealed class BancasDoRecursoSobTrava(
    DistribuicaoDoRecursoDeChamada distribuicao, DestinoForaDeChamada destino,
    CadastroDaBancaSobTrava cadastro, TimeProvider relogio)
{
    internal async Task<BancasReunidas> ReunirAsync(JulgamentoDeRecurso julgamento, Guid? indicada, CancellationToken cancellationToken)
    {
        BancasDoRecurso? chamada = null;
        IReadOnlyList<Guid> possiveis = [];
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazos = new Dictionary<Guid, PrazoDaDecisaoRecorrida>();
        if (julgamento.ChamadaId is null)
        {
            (possiveis, prazos) = await ReunirForaDeChamadaAsync(julgamento, cancellationToken).ConfigureAwait(false);
        }
        else { chamada = (await distribuicao.ReunirAsync([julgamento], cancellationToken).ConfigureAwait(false))[julgamento]; }
        IEnumerable<Guid> ids = chamada is null ? possiveis : chamada.Declaradas;
        if (indicada is { } banca) { ids = ids.Append(banca); }
        IReadOnlySet<Guid> encerradas = await cadastro.TravarExclusivamenteELerEncerradasAsync(julgamento.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        return new(chamada, possiveis, prazos, encerradas);
    }

    private async Task<(IReadOnlyList<Guid>, IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida>)> ReunirForaDeChamadaAsync(
        JulgamentoDeRecurso julgamento, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazos = await destino.LerPrazosAsync([julgamento], cancellationToken).ConfigureAwait(false);
        ConfiguracaoPublicada? vigente = await destino.LerVigenteAsync(julgamento.ProcessoSeletivoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return (DestinoForaDeChamada.BancasPossiveis(julgamento, vigente), prazos);
    }

    internal async Task<Result<DestinoDoRecurso>> ConferirAsync(
        JulgamentoDeRecurso julgamento, BancasReunidas bancas, Guid? indicada, CancellationToken cancellationToken)
    {
        if (julgamento.ChamadaId is null)
        {
            return indicada is { } id
                ? ConferenciaDoEncaminhamentoPelaUnidade.IndicarForaDeChamada(bancas.Possiveis, id, bancas.Encerradas)
                : ConferenciaDoEncaminhamentoPelaUnidade.EncaminharForaDeChamada(bancas.Possiveis, bancas.Encerradas,
                    DestinoForaDeChamada.VersaoDoUltimoPrazo(julgamento, bancas.Prazos));
        }
        RecursoDeChamadaParaAUnidade leitura = await distribuicao.LerParaAUnidadeAsync(
            julgamento.ProcessoSeletivoId, julgamento, bancas.DaChamada, cancellationToken).ConfigureAwait(false);
        return indicada is { } banca
            ? ConferenciaDoEncaminhamentoPelaUnidade.Indicar(leitura, banca, bancas.Encerradas)
            : ConferenciaDoEncaminhamentoPelaUnidade.Encaminhar(leitura);
    }
}
