namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Options;

public sealed class ControleDeEnviosDeEmail : IDisposable
{
    private readonly SemaphoreSlim _controle;

    public ControleDeEnviosDeEmail(IOptions<EmailSmtpOptions> opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        _controle = new SemaphoreSlim(opcoes.Value.EnviosSimultaneos, opcoes.Value.EnviosSimultaneos);
    }

    internal Task AguardarAsync(CancellationToken cancellationToken) => _controle.WaitAsync(cancellationToken);

    internal void Liberar() => _controle.Release();

    public void Dispose() => _controle.Dispose();
}
