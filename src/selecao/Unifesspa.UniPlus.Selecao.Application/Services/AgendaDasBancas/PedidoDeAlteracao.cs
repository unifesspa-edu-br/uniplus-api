namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>O pedido de alterar já lido, com as recusas que ele tem por si, sem consultar o banco.</summary>
internal sealed record PedidoDeAlteracao(SessaoAAlterar Alvo, SessaoPedida Sessao, IReadOnlyList<FieldError> Recusas)
{
    public override string ToString() => nameof(PedidoDeAlteracao);

    internal static PedidoDeAlteracao De(AlterarSessaoDaBancaCommand command) =>
        new(command.Sessao, LeituraDosDadosDaSessao.Ler(command.Dados),
            [.. LeituraDosDadosDaSessao.Ausentes(command.Dados), .. PreparoDoMotivoDaRemarcacao.Recusas(command.MotivoDaRemarcacao)]);
}
