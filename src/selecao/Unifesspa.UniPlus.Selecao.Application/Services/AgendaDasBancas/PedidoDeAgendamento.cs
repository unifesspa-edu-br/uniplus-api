namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>
/// O pedido de agendar já lido, com as recusas que ele tem por si, sem consultar o banco. Sem a chamada informada, a banca fica com o
/// identificador vazio, que nada consulta.
/// </summary>
internal sealed record PedidoDeAgendamento(AcessoAAgendaDasBancas Acesso, BancaNaChamada Banca, SessaoPedida Sessao,
    ParticipantesNoPedido Participantes, IReadOnlyList<FieldError> Recusas)
{
    internal bool ChamadaInformada => Banca.ChamadaId != Guid.Empty;

    public override string ToString() => nameof(PedidoDeAgendamento);

    internal static PedidoDeAgendamento De(AgendarSessaoDaBancaCommand command)
    {
        ParticipantesNoPedido participantes = ParticipantesNoPedido.De(command.Participantes);
        BancaNaChamada banca = new(command.ProcessoSeletivoId, command.Acesso.Ato.Vinculos.BancaId, command.ChamadaId ?? Guid.Empty);
        return new(command.Acesso, banca, LeituraDosDadosDaSessao.Ler(command.Dados), participantes,
            [.. ChamadaAusente(banca), .. LeituraDosDadosDaSessao.Ausentes(command.Dados), .. participantes.Recusas,
                .. PreparoDoMotivoDaRemarcacao.Recusas(command.MotivoDaRemarcacao)]);
    }

    private static IEnumerable<FieldError> ChamadaAusente(BancaNaChamada banca)
    {
        if (banca.ChamadaId == Guid.Empty) yield return LeituraDosDadosDaSessao.Obrigatorio("chamadaId", "Informe a chamada da sessão.");
    }
}
