namespace Unifesspa.UniPlus.Selecao.Infrastructure.Observabilidade;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Infrastructure.Core.Hosting;

/// <summary>
/// Mede os arquivos em verificação a cada minuto. A falha só vai ao log da rotina; a medida
/// <c>uniplus.arquivos.amostra.idade</c> a torna visível enquanto o retrato envelhece.
/// </summary>
public sealed class AmostragemDosArquivosEmVerificacaoHostedService : PeriodicJobHostedService
{
    private static readonly TimeSpan IntervaloDaAmostragem = TimeSpan.FromMinutes(1);

    public AmostragemDosArquivosEmVerificacaoHostedService(
        IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<AmostragemDosArquivosEmVerificacaoHostedService> logger)
        : base(scopeFactory, timeProvider, logger)
    {
    }

    protected override string JobName => "medição dos arquivos em verificação";

    protected override TimeSpan Interval => IntervaloDaAmostragem;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);

        await services.GetRequiredService<AmostragemDosArquivosEmVerificacao>().ExecutarAsync(cancellationToken).ConfigureAwait(false);
    }
}
