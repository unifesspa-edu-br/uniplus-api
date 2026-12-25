namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Data.Common;
using System.Diagnostics;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os instantes marcados num cálculo, em marcas do <see cref="Stopwatch"/>; zero é o instante não observado.</summary>
/// <param name="Entregas">Quantas vezes o consumidor recebeu a mensagem.</param>
internal sealed record InstantesDoCalculo(long Consumidor, long Classificado, long AntesDeSalvar, long Salvo, long Confirmado, int Entregas);

/// <summary>
/// Marca, por fora do código da aplicação, os instantes de um cálculo: o início do consumidor (rastreamento do Wolverine), o fim da
/// classificação (a leitura do último cálculo, que vem logo depois dela), o começo e o fim do SaveChanges do cálculo e a confirmação
/// da transação (interceptadores do EF). Serve a um cálculo por vez.
/// </summary>
/// <remarks>
/// A atividade do Wolverine marca só o início: na mensagem de fila, ela se encerra no primeiro ponto em que o consumidor espera.
/// </remarks>
internal sealed class CronometroDoCalculo : IDisposable
{
    private readonly ActivityListener _rastreio;

    public CronometroDoCalculo()
    {
        _rastreio = new ActivityListener
        {
            ShouldListenTo = static fonte => fonte.Name == "Wolverine",
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStarted = AoIniciar,
        };
        ActivitySource.AddActivityListener(_rastreio);
        Interceptadores = [new NoSalvamento(this), new NaTransacao(this)];
    }

    internal IInterceptor[] Interceptadores { get; }

    internal InstantesDoCalculo Lidos { get; private set; } = new(0, 0, 0, 0, 0, 0);

    internal void Zerar() => Lidos = new(0, 0, 0, 0, 0, 0);

    public void Dispose() => _rastreio.Dispose();

    private void AoIniciar(Activity atividade)
    {
        if (atividade.Kind == ActivityKind.Internal && atividade.OperationName == typeof(ImportacaoDasNotasConfirmada).FullName)
            Lidos = Lidos with { Consumidor = Stopwatch.GetTimestamp(), Entregas = Lidos.Entregas + 1 };
    }

    /// <summary>O leitor de verdade, com a marca do instante em que a classificação terminou de ser montada.</summary>
    internal sealed class Leitor(ILeitorDoUltimoCalculoDaClassificacao leitor, CronometroDoCalculo cronometro) : ILeitorDoUltimoCalculoDaClassificacao
    {
        public Task<UltimoCalculoDaClassificacao?> LerAsync(OcorrenciaDoItemDoEdital item, CancellationToken cancellationToken = default)
        {
            cronometro.Lidos = cronometro.Lidos with { Classificado = Stopwatch.GetTimestamp() };
            return leitor.LerAsync(item, cancellationToken);
        }
    }

    private sealed class NoSalvamento(CronometroDoCalculo cronometro) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (cronometro.Lidos.AntesDeSalvar == 0 && TemCalculoNovo(eventData.Context))
                cronometro.Lidos = cronometro.Lidos with { AntesDeSalvar = Stopwatch.GetTimestamp() };
            return ValueTask.FromResult(result);
        }

        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (cronometro.Lidos is { AntesDeSalvar: > 0, Salvo: 0 })
                cronometro.Lidos = cronometro.Lidos with { Salvo = Stopwatch.GetTimestamp() };
            return ValueTask.FromResult(result);
        }

        // Sem desligar a detecção, olhar o que o contexto acompanha a faria de novo sobre todo o cálculo, e o teste mediria a própria medição.
        private static bool TemCalculoNovo(DbContext? contexto)
        {
            if (contexto is null) return false;
            ChangeTracker acompanhados = contexto.ChangeTracker;
            bool automatica = acompanhados.AutoDetectChangesEnabled;
            acompanhados.AutoDetectChangesEnabled = false;
            bool tem = acompanhados.Entries<CalculoDaClassificacao>().Any(static entrada => entrada.State == EntityState.Added);
            acompanhados.AutoDetectChangesEnabled = automatica;
            return tem;
        }
    }

    private sealed class NaTransacao(CronometroDoCalculo cronometro) : DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(
            DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            if (cronometro.Lidos is { Salvo: > 0, Confirmado: 0 })
                cronometro.Lidos = cronometro.Lidos with { Confirmado = Stopwatch.GetTimestamp() };
            return Task.CompletedTask;
        }
    }
}
