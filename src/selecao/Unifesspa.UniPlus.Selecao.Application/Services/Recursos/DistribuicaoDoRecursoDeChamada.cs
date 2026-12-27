namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne as bancas e decide os recursos contra decisões de chamada.</summary>
public sealed class DistribuicaoDoRecursoDeChamada(BancasDoRecursoDaChamada bancas, IFormaDeEncaminhamentoRepository formas)
{
    internal async Task<Dictionary<JulgamentoDeRecurso, BancasDoRecurso?>> ReunirAsync(
        IReadOnlyList<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken)
    {
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas = [];
        foreach (JulgamentoDeRecurso julgamento in julgamentos.Where(static j => j.ChamadaId is not null && j.EncaminhamentoAtual is null))
        {
            reunidas[julgamento] = await bancas.LerAsync(julgamento, cancellationToken).ConfigureAwait(false);
        }
        return reunidas;
    }

    internal async Task<Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada>> DecidirAsync(
        Guid processo, IReadOnlyDictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas, CancellationToken cancellationToken)
    {
        Guid[] primeiras = [.. reunidas.Values.Where(static b => b?.PrimeiraBancaDaAnalise is not null)
            .Select(static b => b!.PrimeiraBancaDaAnalise!.Value).Distinct().Order()];
        foreach (Guid primeira in primeiras) { await formas.TravarAsync(processo, primeira, cancellationToken).ConfigureAwait(false); }
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> relidas = await bancas.RelerAsync(reunidas.Keys, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, FormaEmVigor> modos = primeiras.Length == 0
            ? new Dictionary<Guid, FormaEmVigor>() : await formas.ObterEmVigorAsync(processo, primeiras, cancellationToken).ConfigureAwait(false);
        return reunidas.ToDictionary(static par => par.Key, par => Mudaram(par.Value, relidas[par.Key])
            ? new DecisaoDoEncaminhamentoDaChamada(null, null, "as bancas mudaram durante o encaminhamento") : Decidir(relidas[par.Key], modos));
    }

    private static bool Mudaram(BancasDoRecurso? antes, BancasDoRecurso? depois) =>
        antes is null ? depois is not null : depois is null
        || antes.PrimeiraBancaDaAnalise != depois.PrimeiraBancaDaAnalise
        || !antes.Declaradas.SetEquals(depois.Declaradas)
        || !antes.QueAtendem.Select(static banca => banca.Id).SequenceEqual(depois.QueAtendem.Select(static banca => banca.Id));

    private static DecisaoDoEncaminhamentoDaChamada Decidir(BancasDoRecurso? bancas, IReadOnlyDictionary<Guid, FormaEmVigor> modos)
    {
        if (bancas is null) { return new(null, null, "convocação não encontrada"); }
        if (bancas.PrimeiraBancaDaAnalise is not { } primeira) { return new(null, null, "análise não identificada"); }
        if (modos[primeira].Forma != FormaDeEncaminhamento.Automatica) { return new(null, null, "modo manual ou não definido"); }
        if (bancas.QueAtendem is [{ ImpedeQuemAvaliouDeJulgarORecurso: not true, CandidatosAtendidos.Count: 0 } unica])
        {
            return new(unica.Id, bancas.VersaoConfiguracaoId, null);
        }
        string motivo = bancas.QueAtendem switch
        {
            [] or [{ CandidatosAtendidos.Count: > 0 }] => "nenhuma banca apta",
            [_] => "falta saber quem avaliou a pessoa",
            _ => "mais de uma banca apta",
        };
        return new(null, null, motivo);
    }
}
