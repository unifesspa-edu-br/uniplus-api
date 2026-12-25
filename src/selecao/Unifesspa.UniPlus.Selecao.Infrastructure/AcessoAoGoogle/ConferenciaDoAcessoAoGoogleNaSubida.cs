namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>Registra, quando a aplicação sobe, o que falta para a integração com o Google funcionar.</summary>
internal sealed partial class ConferenciaDoAcessoAoGoogleNaSubida(
    ConfiguracaoDoAcessoAoGoogle configuracao, ILogger<ConferenciaDoAcessoAoGoogleNaSubida> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (configuracao.Situacao == SituacaoDaIntegracaoComOGoogle.LigadaComConfiguracaoIncompleta)
        {
            LogConfiguracaoIncompleta(logger, string.Join(", ", configuracao.OpcoesNaoInformadas));
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Error, Message = "A integração com o Google para as salas de videoconferência ficou desligada, porque a configuração está incompleta. Opções não informadas: {Opcoes}")]
    private static partial void LogConfiguracaoIncompleta(ILogger logger, string opcoes);
}
