namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Encaminha à banca os julgamentos em curso, sem confirmar a transação. O que já tem banca continua com ela, mesmo que o edital
/// passe a indicar outra. A banca que a unidade encerrou não recebe encaminhamento novo. Fora de chamada, o recurso vai à única banca
/// que pode julgá-lo na configuração vigente. Contra o resultado de uma chamada, vale a versão em que a pessoa foi convocada, e o
/// sistema só escolhe a banca no modo automático. Sem destino, o recurso aguarda. Chame com o processo travado e
/// depois de reunir os recursos: a configuração e os prazos são os lidos agora.
/// </summary>
public sealed partial class EncaminhamentoDosRecursos(
    IJulgamentosDeRecurso julgamentos,
    DestinoForaDeChamada destinoFora,
    DistribuicaoDoRecursoDeChamada distribuicao,
    CadastroDaBancaSobTrava bancasSobTrava,
    TimeProvider relogio,
    ILogger<EncaminhamentoDosRecursos> logger)
{
    private sealed record Destino(Guid BancaId, Guid VersaoRegenteId);

    public async Task EncaminharAsync(
        Guid processoSeletivoId, IReadOnlyList<JulgamentoDeRecurso> emCurso, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(emCurso);
        if (emCurso.Count == 0) { return; }

        DateTimeOffset instante = relogio.GetUtcNow();
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazosLidos = await destinoFora.LerPrazosAsync(emCurso, cancellationToken).ConfigureAwait(false);
        bool precisaDaVigente = emCurso.Any(static julgamento => julgamento is { EncaminhamentoAtual: null, ChamadaId: null });
        ConfiguracaoPublicada? vigente = precisaDaVigente ? await destinoFora.LerVigenteAsync(processoSeletivoId, instante, cancellationToken).ConfigureAwait(false) : null;
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> daChamada = await distribuicao.ReunirAsync(emCurso, cancellationToken).ConfigureAwait(false);
        Dictionary<JulgamentoDeRecurso, IReadOnlyList<Guid>> possiveis = ReunirBancas(emCurso, vigente, daChamada);
        IReadOnlySet<Guid> encerradas = await TravarAsync(processoSeletivoId, possiveis, daChamada, cancellationToken).ConfigureAwait(false);
        Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada> decisoes =
            await distribuicao.DecidirAsync(processoSeletivoId, daChamada, cancellationToken).ConfigureAwait(false);
        List<(JulgamentoDeRecurso Julgamento, Destino Destino)> escolhidos = EscolherDestinos(emCurso, possiveis, decisoes, prazosLidos);
        await EncaminharAsBancasAbertasAsync(escolhidos, encerradas, instante, cancellationToken).ConfigureAwait(false);
    }

    private Task<IReadOnlySet<Guid>> TravarAsync(Guid processoId, Dictionary<JulgamentoDeRecurso, IReadOnlyList<Guid>> possiveis,
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> daChamada, CancellationToken cancellationToken)
    {
        IEnumerable<Guid> todas = possiveis.Values.SelectMany(static ids => ids);
        return daChamada.Count > 0 ? bancasSobTrava.TravarExclusivamenteELerEncerradasAsync(processoId, todas, cancellationToken)
            : bancasSobTrava.TravarELerEncerradasAsync(processoId, todas, cancellationToken);
    }

    private static Dictionary<JulgamentoDeRecurso, IReadOnlyList<Guid>> ReunirBancas(
        IReadOnlyList<JulgamentoDeRecurso> emCurso, ConfiguracaoPublicada? vigente,
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> daChamada)
    {
        Dictionary<JulgamentoDeRecurso, IReadOnlyList<Guid>> possiveis = [];
        foreach (JulgamentoDeRecurso julgamento in emCurso)
        {
            if (julgamento.EncaminhamentoAtual is { } atual) { possiveis[julgamento] = [atual.BancaId]; }
            else if (julgamento.ChamadaId is null) { possiveis[julgamento] = DestinoForaDeChamada.BancasPossiveis(julgamento, vigente); }
            else
            {
                BancasDoRecurso? bancas = daChamada[julgamento];
                possiveis[julgamento] = bancas is null ? [] : [.. bancas.Declaradas];
            }
        }
        return possiveis;
    }

    private List<(JulgamentoDeRecurso, Destino)> EscolherDestinos(
        IReadOnlyList<JulgamentoDeRecurso> emCurso, Dictionary<JulgamentoDeRecurso, IReadOnlyList<Guid>> possiveis,
        Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada> daChamada, IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes)
    {
        List<(JulgamentoDeRecurso, Destino)> escolhidos = [];
        foreach (JulgamentoDeRecurso julgamento in emCurso)
        {
            Destino? destino = julgamento.ChamadaId is null
                ? EscolherDestinoForaDeChamada(julgamento, possiveis[julgamento], prazoDasDecisoes)
                : DestinoNaChamada(julgamento, daChamada.GetValueOrDefault(julgamento));
            if (destino is not null) { escolhidos.Add((julgamento, destino)); }
        }

        return escolhidos;
    }

    // A banca encerrada só se retira depois de escolhido o destino: fora da contagem, sobraria como única uma outra, que não é a do
    // recurso.
    private async Task EncaminharAsBancasAbertasAsync(
        List<(JulgamentoDeRecurso Julgamento, Destino Destino)> escolhidos, IReadOnlySet<Guid> encerradas, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        foreach ((JulgamentoDeRecurso julgamento, Destino destino) in escolhidos)
        {
            if (encerradas.Contains(destino.BancaId))
            {
                LogSemEncaminhamento(logger, julgamento.ProcessoSeletivoId, julgamento.Id, "banca encerrada");
                continue;
            }

            await EncaminharAoDestinoAsync(julgamento, destino, instante, cancellationToken).ConfigureAwait(false);
        }
    }

    private Destino? EscolherDestinoForaDeChamada(
        JulgamentoDeRecurso julgamento, IReadOnlyList<Guid> possiveis,
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes) =>
        (julgamento.EncaminhamentoAtual?.BancaId ?? UnicaBancaPossivel(julgamento, possiveis)) is { } banca
            ? new(banca, DestinoForaDeChamada.VersaoDoUltimoPrazo(julgamento, prazoDasDecisoes))
            : null;

    private Guid? UnicaBancaPossivel(JulgamentoDeRecurso julgamento, IReadOnlyList<Guid> possiveis)
    {
        if (possiveis.Count == 1) { return possiveis[0]; }

        LogSemEncaminhamento(logger, julgamento.ProcessoSeletivoId, julgamento.Id, possiveis.Count == 0 ? "nenhuma banca apta" : "mais de uma banca apta");
        return null;
    }

    // A banca escolhida e a versão da chamada não mudam. Sem banca ainda, a única que atende a pessoa só a recebe quando isso não
    // depende de saber quem a avaliou nem o que ela comprova.
    private Destino? DestinoNaChamada(JulgamentoDeRecurso julgamento, DecisaoDoEncaminhamentoDaChamada? decisao)
    {
        if (julgamento.EncaminhamentoAtual is { } atual) { return new(atual.BancaId, atual.VersaoRegenteId); }

        if (decisao is { Banca: { } banca, Versao: { } versao })
        {
            return new(banca, versao);
        }

        LogSemEncaminhamento(logger, julgamento.ProcessoSeletivoId, julgamento.Id, MotivoDaEspera(decisao!.Situacao));
        return null;
    }

    private static string MotivoDaEspera(SituacaoDoEncaminhamentoDaChamada situacao) => situacao switch
    {
        SituacaoDoEncaminhamentoDaChamada.BancasMudaram => "as bancas mudaram durante o encaminhamento",
        SituacaoDoEncaminhamentoDaChamada.ConvocacaoNaoEncontrada => "convocação não encontrada",
        SituacaoDoEncaminhamentoDaChamada.AnaliseNaoIdentificada => "análise não identificada",
        SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca => "modo manual ou não definido",
        SituacaoDoEncaminhamentoDaChamada.QuemAvaliouDesconhecido => "falta saber quem avaliou a pessoa",
        SituacaoDoEncaminhamentoDaChamada.SemBancaApta => "nenhuma banca apta",
        SituacaoDoEncaminhamentoDaChamada.DestinoNaoDefinido => "destino não definido",
        _ => throw new ArgumentOutOfRangeException(nameof(situacao), situacao, "Situação sem motivo de espera."),
    };

    private async Task EncaminharAoDestinoAsync(
        JulgamentoDeRecurso julgamento, Destino destino, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<EncaminhamentoDoRecurso> encaminhamento = julgamento.Encaminhar(destino.BancaId, destino.VersaoRegenteId, instante);
        if (encaminhamento.IsFailure)
        {
            throw new InvalidOperationException($"O julgamento {julgamento.Id} não pôde ser encaminhado ({encaminhamento.Error?.Code}).");
        }

        await julgamentos.PrepararGravacaoAsync(julgamento, cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Recurso sem encaminhamento no processo {ProcessoSeletivoId}: o julgamento {JulgamentoId} aguarda banca, {Motivo}")]
    private static partial void LogSemEncaminhamento(ILogger logger, Guid processoSeletivoId, Guid julgamentoId, string motivo);
}
