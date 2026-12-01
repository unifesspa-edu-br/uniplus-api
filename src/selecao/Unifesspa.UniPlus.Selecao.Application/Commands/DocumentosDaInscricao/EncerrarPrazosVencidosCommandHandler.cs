namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Kernel.Results;

using Microsoft.Extensions.Options;

using Services;

public static class EncerrarPrazosVencidosCommandHandler
{
    public static async Task<(Result<int> Resposta, IEnumerable<object> Mensagens)> Handle(
        EncerrarPrazosVencidosCommand command, IEncerramentoDoPrazoRepository repositorio,
        PrazoDoFormularioResolver resolver, IOptions<EncerramentoDoPrazoOptions> opcoes,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(timeProvider);
        List<object> mensagens = [];
        foreach (Guid processo in await repositorio.ListarProcessosAsync(cancellationToken).ConfigureAwait(false))
            await AcrescentarAsync(processo, repositorio, resolver, opcoes.Value.TamanhoDoLote, timeProvider.GetUtcNow(), mensagens, cancellationToken).ConfigureAwait(false);
        return (Result<int>.Success(mensagens.Count), mensagens);
    }

    private static async Task AcrescentarAsync(Guid processo, IEncerramentoDoPrazoRepository repositorio,
        PrazoDoFormularioResolver resolver, int limite, DateTimeOffset agora, List<object> mensagens, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> prazos = await resolver.PrazosAsync(processo, cancellationToken).ConfigureAwait(false);
        if (prazos.IsFailure)
            throw new InvalidOperationException($"Não foi possível resolver os prazos do processo {processo}: {prazos.Error}");
        foreach ((CodigoDoFormulario codigo, DateTimeOffset fim) in prazos.Value!
            .Where(prazo => prazo.Value.Fim is { } fim && fim < agora)
            .Select(prazo => (prazo.Key, prazo.Value.Fim.GetValueOrDefault())))
        {
            IReadOnlyList<Guid> ids = await repositorio.ListarPreenchimentosAsync(processo, codigo.Valor, fim, limite, cancellationToken).ConfigureAwait(false);
            mensagens.AddRange(ids.Select(id => new EncerrarPrazoDoPreenchimentoCommand(id, fim)));
        }
    }
}
