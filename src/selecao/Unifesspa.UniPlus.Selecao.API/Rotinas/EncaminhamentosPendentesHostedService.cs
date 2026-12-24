namespace Unifesspa.UniPlus.Selecao.API.Rotinas;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

/// <summary>
/// Percorre, no intervalo de <see cref="EncaminhamentoAsBancasOptions"/>, todas as páginas de convocações com formulário enviado. Todas as
/// réplicas agendam; a exclusividade de cada página é do handler.
/// </summary>
internal sealed class EncaminhamentosPendentesHostedService : PeriodicJobHostedService
{
    private readonly EncaminhamentoAsBancasOptions _opcoes;

    public EncaminhamentosPendentesHostedService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        IOptions<EncaminhamentoAsBancasOptions> options,
        ILogger<EncaminhamentosPendentesHostedService> logger)
        : base(scopeFactory, timeProvider, logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _opcoes = options.Value;
    }

    protected override string JobName => "encaminhamento às bancas de quem espera";

    protected override TimeSpan Interval => _opcoes.Intervalo;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ICommandBus bus = services.GetRequiredService<ICommandBus>();
        Guid? ultima = null;
        do
        {
            ultima = (await bus.Send(new ConferirEncaminhamentosPendentesCommand(ultima), cancellationToken).ConfigureAwait(false)).UltimaConvocacaoId;
        }
        while (ultima is not null);
    }
}
