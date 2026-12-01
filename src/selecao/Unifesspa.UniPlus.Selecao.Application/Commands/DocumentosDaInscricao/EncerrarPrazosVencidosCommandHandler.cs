namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;

using Kernel.Results;

using Microsoft.Extensions.Options;

using Services;

public static class EncerrarPrazosVencidosCommandHandler
{
    public static async Task<(Result<int> Resposta, IEnumerable<object> Mensagens)> Handle(
        EncerrarPrazosVencidosCommand command, IEncerramentoDoPrazoRepository repositorio,
        PrazosAEncerrarDoProcesso prazos, IOptions<EncerramentoDoPrazoOptions> opcoes,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(prazos);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(timeProvider);
        List<object> mensagens = [];
        foreach (Guid processo in await repositorio.ListarProcessosAsync(cancellationToken).ConfigureAwait(false))
            await AcrescentarAsync(processo, prazos, opcoes.Value.TamanhoDoLote, timeProvider.GetUtcNow(), mensagens, cancellationToken).ConfigureAwait(false);
        return (Result<int>.Success(mensagens.Count), mensagens);
    }

    private static async Task AcrescentarAsync(Guid processo, PrazosAEncerrarDoProcesso prazos,
        int limite, DateTimeOffset agora, List<object> mensagens, CancellationToken cancellationToken)
    {
        IReadOnlyList<(CodigoDoFormulario CodigoDoFormulario, DateTimeOffset Fim, IReadOnlyList<Guid> Preenchimentos)> pendentes = await prazos.ListarAsync(processo, agora, limite, cancellationToken).ConfigureAwait(false);
        foreach ((CodigoDoFormulario CodigoDoFormulario, DateTimeOffset Fim, IReadOnlyList<Guid> Preenchimentos) prazo in pendentes)
            mensagens.AddRange(prazo.Preenchimentos.Select(id => new EncerrarPrazoDoPreenchimentoCommand(id, prazo.Fim)));
    }
}
