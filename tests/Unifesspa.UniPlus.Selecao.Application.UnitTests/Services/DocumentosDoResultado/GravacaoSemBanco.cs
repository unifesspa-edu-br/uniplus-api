namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Faz o papel das transações do banco: diz se há uma aberta e, com a trava ocupada, adianta o relógio e tenta de novo.</summary>
internal sealed class GravacaoSemBanco(FakeTimeProvider relogio) : IGravacaoEmTransacaoCurta, ILeituraNoMesmoInstante
{
    internal static readonly TimeSpan Espera = TimeSpan.FromSeconds(10);

    internal bool TransacaoAberta { get; private set; }
    internal int EsperasPelaTrava { get; private set; }

    public async Task ExecutarAsync(Func<CancellationToken, Task> operacao, CancellationToken cancellationToken)
    {
        while (!await TentarAsync(operacao, cancellationToken))
        {
            EsperasPelaTrava++;
            relogio.Advance(Espera);
        }
    }

    public Task<T> LerAsync<T>(Func<CancellationToken, Task<T>> leitura, CancellationToken cancellationToken) =>
        NaTransacaoAsync(() => leitura(cancellationToken));

    private async Task<bool> TentarAsync(Func<CancellationToken, Task> operacao, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return await NaTransacaoAsync(async () =>
            {
                await operacao(cancellationToken);
                return true;
            });
        }
        catch (EsperaPelaTravaEsgotadaException)
        {
            return false;
        }
    }

    private async Task<T> NaTransacaoAsync<T>(Func<Task<T>> operacao)
    {
        TransacaoAberta = true;
        try
        {
            return await operacao();
        }
        finally
        {
            TransacaoAberta = false;
        }
    }
}
