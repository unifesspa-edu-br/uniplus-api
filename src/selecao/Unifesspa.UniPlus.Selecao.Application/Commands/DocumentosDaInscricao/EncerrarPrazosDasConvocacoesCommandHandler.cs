namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

using Domain.Interfaces;

using Kernel.Results;

using Microsoft.Extensions.Options;

using Services.Convocacoes;

/// <summary>Separado do encerramento da inscrição, para a falha de um não parar o outro.</summary>
public static class EncerrarPrazosDasConvocacoesCommandHandler
{
    public static async Task<(Result<int> Resposta, IEnumerable<object> Mensagens)> Handle(
        EncerrarPrazosDasConvocacoesCommand command, IEncerramentoDoPrazoRepository repositorio,
        PrazosAEncerrarDasConvocacoes prazos, IOptions<EncerramentoDoPrazoOptions> opcoes,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(prazos);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(timeProvider);
        List<object> mensagens = [];
        foreach (Guid processo in await repositorio.ListarProcessosDasConvocacoesAsync(cancellationToken).ConfigureAwait(false))
        {
            IReadOnlyList<EnvioAEncerrar> envios = await prazos
                .ListarAsync(processo, timeProvider.GetUtcNow(), opcoes.Value.TamanhoDoLote, cancellationToken).ConfigureAwait(false);
            mensagens.AddRange(envios.Select(static envio => new EncerrarPrazoDoPreenchimentoCommand(envio.PreenchimentoId, envio.Fim)));
        }

        return (Result<int>.Success(mensagens.Count), mensagens);
    }
}
