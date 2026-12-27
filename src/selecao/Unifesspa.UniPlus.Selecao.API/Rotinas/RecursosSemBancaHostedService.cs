namespace Unifesspa.UniPlus.Selecao.API.Rotinas;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

/// <summary>
/// Percorre, no intervalo de <see cref="EncaminhamentoAsBancasOptions"/>, os recursos que esperam banca, para encaminhar os que passaram
/// a ter destino: a unidade mudou para o modo automático ou uma banca ficou pronta. A exclusividade de cada página é do handler.
/// </summary>
internal sealed class RecursosSemBancaHostedService : PeriodicJobHostedService
{
    private readonly EncaminhamentoAsBancasOptions _opcoes;

    public RecursosSemBancaHostedService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider,
        IOptions<EncaminhamentoAsBancasOptions> options, ILogger<RecursosSemBancaHostedService> logger)
        : base(scopeFactory, timeProvider, logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _opcoes = options.Value;
    }

    protected override string JobName => "encaminhamento dos recursos sem banca";

    protected override TimeSpan Interval => _opcoes.Intervalo;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ICommandBus bus = services.GetRequiredService<ICommandBus>();
        Guid? ultimo = null;
        do
        {
            ultimo = (await bus.Send(new ConferirRecursosSemBancaCommand(ultimo), cancellationToken).ConfigureAwait(false)).UltimoJulgamentoId;
        }
        while (ultimo is not null);
    }
}
