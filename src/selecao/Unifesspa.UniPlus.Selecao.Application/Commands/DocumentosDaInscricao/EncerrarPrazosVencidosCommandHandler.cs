namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

using Domain.Interfaces;

using Kernel.Results;

using Microsoft.Extensions.Options;

using Services;

public static class EncerrarPrazosVencidosCommandHandler
{
    public static async Task<(Result<int> Resposta, IEnumerable<object> Mensagens)> Handle(
        EncerrarPrazosVencidosCommand command, IEncerramentoDoPrazoRepository repositorio,
        LeituraIsoladaDosPrazos prazos, IOptions<EncerramentoDoPrazoOptions> opcoes,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(prazos);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(timeProvider);
        List<object> mensagens = [];
        foreach (Guid processo in await repositorio.ListarProcessosAsync(cancellationToken).ConfigureAwait(false))
            mensagens.AddRange(await prazos.ListarAsync(processo, timeProvider.GetUtcNow(), opcoes.Value.TamanhoDoLote, cancellationToken).ConfigureAwait(false));
        return (Result<int>.Success(mensagens.Count), mensagens);
    }
}
