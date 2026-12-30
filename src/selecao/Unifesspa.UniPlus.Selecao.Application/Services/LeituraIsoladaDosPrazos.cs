namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Runtime.CompilerServices;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>Isola a leitura de cada processo para que uma falha não interrompa os demais.</summary>
public sealed partial class LeituraIsoladaDosPrazos(
    IServiceScopeFactory escopos, MetricasDasFalhasDeLeituraDosPrazos metricas, ILogger<LeituraIsoladaDosPrazos> logger)
{
    public async Task<IReadOnlyList<object>> ListarAsync(Guid processo, DateTimeOffset agora, int limite, CancellationToken cancellationToken)
        => await ListarAsync(processo, "formularios", sp => LerAsync(sp, processo, agora, limite, cancellationToken), cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<object>> ListarConvocacoesAsync(Guid processo, DateTimeOffset agora, int limite, CancellationToken cancellationToken)
        => await ListarAsync(processo, "convocacoes", sp => LerConvocacoesAsync(sp, processo, agora, limite, cancellationToken), cancellationToken).ConfigureAwait(false);

    private async Task<IReadOnlyList<object>> ListarAsync(Guid processo, string rotina,
        Func<IServiceProvider, Task<IReadOnlyList<object>>> ler, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return await LerEmEscopoAsync(ler, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception erro)
        {
            cancellationToken.ThrowIfCancellationRequested();
            metricas.RegistrarFalha(processo, rotina);
            LogFalha(logger, processo, rotina, erro.GetType().Name, erro.InnerException?.GetType().Name);
            return [];
        }
    }

    private async Task<IReadOnlyList<object>> LerEmEscopoAsync(Func<IServiceProvider, Task<IReadOnlyList<object>>> ler, CancellationToken cancellationToken)
    {
        using IDisposable suspensao = AmbienteDoPedido.Suspender();
        AsyncServiceScope escopo = escopos.CreateAsyncScope();
        await using ConfiguredAsyncDisposable descarte = escopo.ConfigureAwait(false);
        IReadOnlyList<object> mensagens = await ler(escopo.ServiceProvider).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return mensagens;
    }

    private static async Task<IReadOnlyList<object>> LerAsync(IServiceProvider servicos, Guid processo, DateTimeOffset agora, int limite, CancellationToken cancellationToken)
    {
        PrazosAEncerrarDoProcesso prazos = servicos.GetRequiredService<PrazosAEncerrarDoProcesso>();
        IReadOnlyList<(CodigoDoFormulario CodigoDoFormulario, DateTimeOffset Fim, IReadOnlyList<Guid> Preenchimentos)> pendentes =
            await prazos.ListarAsync(processo, agora, limite, cancellationToken).ConfigureAwait(false);
        return [.. pendentes.SelectMany(prazo => prazo.Preenchimentos.Select(id => new EncerrarPrazoDoPreenchimentoCommand(id, prazo.Fim)))];
    }

    private static async Task<IReadOnlyList<object>> LerConvocacoesAsync(IServiceProvider servicos, Guid processo, DateTimeOffset agora, int limite, CancellationToken cancellationToken)
    {
        PrazosAEncerrarDasConvocacoes prazos = servicos.GetRequiredService<PrazosAEncerrarDasConvocacoes>();
        IReadOnlyList<EnvioAEncerrar> envios = await prazos.ListarAsync(processo, agora, limite, cancellationToken).ConfigureAwait(false);
        return [.. envios.Select(static envio => new EncerrarPrazoDoPreenchimentoCommand(envio.PreenchimentoId, envio.Fim))];
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falha ao ler os prazos do processo {ProcessoId} na rotina {Rotina}; tipo: {TipoDaFalha}; causa interna: {TipoDaCausa}")]
    private static partial void LogFalha(ILogger logger, Guid processoId, string rotina, string tipoDaFalha, string? tipoDaCausa);
}
