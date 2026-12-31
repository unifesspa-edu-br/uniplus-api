namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Wolverine.Attributes;

public static class AtualizarSalasDaSessaoHandler
{
    // As chamadas ao Google ocorrem entre transações curtas para não manter travas durante a espera.
    [NonTransactional]
    public static async Task<AtualizarSalasDaSessao?> Handle(
        AtualizarSalasDaSessao mensagem, IAtualizacaoDasSalas atualizacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(atualizacao);
        DateTimeOffset? data = await atualizacao.AtualizarAsync(mensagem, cancellationToken).ConfigureAwait(false);
        return data is null ? null : mensagem with { NaoAntesDe = data };
    }
}
