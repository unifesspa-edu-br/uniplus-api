namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O pedido já lido e a justificativa já cifrada, ausente quando ele não a traz ou tem recusa.</summary>
internal sealed record PresencasPreparadas(SessaoAAlterar Alvo, PresencasPedidas Pedidas, TextoSensivelCifrado? Justificativa)
{
    public override string ToString() => nameof(PresencasPreparadas);
}

/// <summary>O que se faz antes dos bloqueios: a cifra depende de outro serviço e não deve prender as linhas.</summary>
public sealed class PreparoDasPresencas(ICifradorDeTextoSensivel cifrador)
{
    internal async Task<PresencasPreparadas> PrepararAsync(RegistrarPresencasCommand command, CancellationToken cancellationToken)
    {
        PresencasPedidas pedidas = PresencasNoPedido.Ler(command);
        TextoSensivelCifrado? justificativa = pedidas is { JustificativaInformada: true, Recusas.Count: 0 }
            ? await cifrador.CifrarAsync(TextoSensivel.Criar(command.JustificativaDaCorrecao), cancellationToken).ConfigureAwait(false) : null;
        return new(command.Sessao, pedidas, justificativa);
    }
}
