namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed partial class RemocaoDosArquivosAApagar(
    IDocumentoDaInscricaoRepository documentosDaInscricao,
    IArquivoDoCandidatoStorage armazenamentoDoCandidato,
    TimeProvider clock,
    ILogger<RemocaoDosArquivosAApagar> logger)
{
    public async Task RemoverAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset agora = clock.GetUtcNow();
        while (true)
        {
            IReadOnlyList<ArquivoAApagar> lote = await documentosDaInscricao
                .ListarChavesVencidasAsync(agora, RemocaoDeEnviosPendentesVencidos.TamanhoDoLote, cancellationToken)
                .ConfigureAwait(false);
            bool houveFalha = !await LimparLoteDeChavesAsync(lote, cancellationToken).ConfigureAwait(false);

            if (houveFalha || lote.Count < RemocaoDeEnviosPendentesVencidos.TamanhoDoLote)
            {
                return;
            }
        }
    }

    private async Task<bool> LimparLoteDeChavesAsync(IReadOnlyList<ArquivoAApagar> lote, CancellationToken cancellationToken)
    {
        bool semFalha = true;
        foreach (ArquivoAApagar chave in lote)
        {
            if (await RemoverChaveAgendadaAsync(chave, cancellationToken).ConfigureAwait(false))
            {
                await documentosDaInscricao.RemoverChaveAgendadaAsync(chave.Id, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                semFalha = false;
            }
        }

        return semFalha;
    }

    private async Task<bool> RemoverChaveAgendadaAsync(ArquivoAApagar chave, CancellationToken cancellationToken)
    {
        try
        {
            await armazenamentoDoCandidato.RemoverDefinitivoAsync(chave.ObjectKey, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A chave é composta só por identificadores; o nome do arquivo nunca entra nela.
            LogFalhaAoRemoverChaveAgendada(logger, chave.Id, chave.ObjectKey, ex);
            return false;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Falha ao remover a chave agendada {ObjectKey} ({RegistroId}); ela fica para a próxima execução")]
    private static partial void LogFalhaAoRemoverChaveAgendada(ILogger logger, Guid registroId, string objectKey, Exception exception);
}
