namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record SolicitarCopiaDosArquivosPendentesCommand : ICommand<Result>;

public static partial class SolicitarCopiaDosArquivosPendentesCommandHandler
{
    public static async Task<(Result Resposta, IEnumerable<object> Mensagens)> Handle(
        SolicitarCopiaDosArquivosPendentesCommand command, IModeloDeDocumentoRepository repository,
        TimeProvider clock, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(logger);
        IReadOnlyList<ModeloDeDocumento> modelos = await repository.ListarAtivosComCopiaPendenteAsync(cancellationToken).ConfigureAwait(false);
        foreach (ModeloDeDocumento modelo in modelos) modelo.SolicitarCopiaDosArquivosPendentes(clock);
        object[] mensagens = [.. modelos.SelectMany(m => m.DequeueDomainEvents()).Cast<object>()];
        LogSolicitadas(logger, mensagens.Length);
        return (Result.Success(), mensagens);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Solicitadas {Quantidade} cópias de arquivos de modelos")]
    private static partial void LogSolicitadas(ILogger logger, int quantidade);
}
