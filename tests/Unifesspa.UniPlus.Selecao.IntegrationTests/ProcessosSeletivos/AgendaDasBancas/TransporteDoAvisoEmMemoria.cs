namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Collections.Concurrent;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

internal sealed class TransporteDoAvisoEmMemoria : ITransporteDeEmail
{
    private readonly ConcurrentQueue<EnviarEmail> _aceitas = new();
    private readonly ConcurrentDictionary<string, TaskCompletionSource<EnviarEmail>> _primeiras = new(StringComparer.Ordinal);

    internal IReadOnlyCollection<EnviarEmail> AceitasPara(string endereco) =>
        [.. _aceitas.Where(email => email.Destinatario == endereco)];

    internal Task<EnviarEmail> AguardarPrimeiraAsync(string endereco) => Primeira(endereco).Task.WaitAsync(TimeSpan.FromSeconds(45));

    private TaskCompletionSource<EnviarEmail> Primeira(string endereco) =>
        _primeiras.GetOrAdd(endereco, static _ => new(TaskCreationOptions.RunContinuationsAsynchronously));

    public async Task EnviarAsync(EnviarEmail mensagem, Func<Task> aoIniciarEnvio, Func<Task> aoAceitar, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await aoIniciarEnvio();
        await aoAceitar();
        _aceitas.Enqueue(mensagem);
        Primeira(mensagem.Destinatario).TrySetResult(mensagem);
    }
}
